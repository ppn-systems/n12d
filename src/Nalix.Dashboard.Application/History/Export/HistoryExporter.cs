// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.History;
using Nalix.Dashboard.Domain.History.Export;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Application.History.Export;

/// <summary>
/// Copies recorded history from the server into a file, in pieces.
/// </summary>
/// <remarks>
/// Nothing is saved unless every piece arrived. What to read is planned by <see cref="HistoryExportPlan"/> and joined by
/// <see cref="HistoryRowJoiner"/>.
/// </remarks>
/// <param name="reader">Asks the server.</param>
/// <param name="documents">Creates the files.</param>
/// <param name="files">Hands them to the browser.</param>
/// <param name="pause">Waits between requests; for tests.</param>
public sealed class HistoryExporter(
    IHistoryReader reader, IHistoryDocuments documents, IFileSaver files, Func<TimeSpan, CancellationToken, Task>? pause = null)
{
    /// <summary>
    /// A counter that differs in every sample, read along to notice two samples in one bucket.
    /// </summary>
    public const string ProbeMetric = "Process.UptimeMs";

    private const int FlushBytes = 256 * 1024;

    /// <summary>Exports.</summary>
    /// <param name="info">What to export and how to describe it.</param>
    /// <param name="progress">Told after every piece.</param>
    /// <param name="ct">Cancels the export; nothing is saved then.</param>
    /// <returns>The result, once the download was triggered.</returns>
    /// <exception cref="NoticeException">The export could not be finished. Nothing was saved.</exception>
    public async Task<HistoryExportResult> RunAsync(HistoryFileInfo info, Action<HistoryExportProgress>? progress, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(info);
        HistoryExportRequest request = info.Request;
        Run? run = null;
        try
        {
            // Read again: the server has recorded more since the page was opened.
            HistoryCatalog catalog = await reader.GetHistoryCatalogAsync(request.From, request.To, ct);
            long offset = (long)info.Zone.GetUtcOffset(DateTimeOffset.FromUnixTimeMilliseconds(request.From)).TotalMilliseconds;
            HistoryExportPlan plan = HistoryExportPlan.Create(catalog, request, offset);
            if (request.Metrics.Count == 0)
            {
                throw new NoticeException(new Notice(NoticeCode.ExportEmpty));
            }

            if (plan.Check(request.Format) is { } problem)
            {
                throw new NoticeException(problem);
            }

            bool probe = request.ReadsEverySample && !request.Metrics.Contains(ProbeMetric) && catalog.Metrics.Contains(ProbeMetric);
            HistoryBlockReader blocks = new(reader, probe ? [.. request.Metrics, ProbeMetric] : request.Metrics, pause ?? Task.Delay);

            await using IFileDraft draft = await files.BeginAsync();
            using IHistoryDocument document = documents.Create(info);
            document.Begin();
            run = new Run(info, document, draft, plan, offset, progress);
            foreach (HistorySegment segment in plan.Segments)
            {
                await (request.ReadsEverySample ? READ_SAMPLES(blocks, segment, run, onGrid: !request.EverySample, ct) : READ_BUCKETS(blocks, segment, run, ct));
            }

            return await run.CloseAsync(blocks.Requests, ct);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException && !ct.IsCancellationRequested)
        {
            // A request that was cancelled, but not by the user, lost its connection. So did one that finds none any more.
            Notice why = ex is OperationCanceledException ? new Notice(NoticeCode.AnswerLost) : Notice.From(ex);
            why = why.Code == NoticeCode.NotConnected ? new Notice(NoticeCode.AnswerLost) : why;
            throw new NoticeException(
                why.Code is NoticeCode.ExportEmpty or NoticeCode.ExportTooLong ? why : new Notice(NoticeCode.ExportFailed, (int)((run?.Done ?? 0) * 100), why));
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
        {
            // The connection was closed under a cancelled export, for example by switching servers.
            throw new OperationCanceledException(ex.Message, ex, ct);
        }
    }

    private static async Task READ_BUCKETS(HistoryBlockReader blocks, HistorySegment segment, Run run, CancellationToken ct)
    {
        for (long done = 0; done < segment.Buckets;)
        {
            int count = (int)Math.Min(blocks.Points, segment.Buckets - done);
            HistoryBlock block = await blocks.ReadAsync(segment.From + (done * segment.StepMs), segment.StepMs, count, ct);
            for (int b = 0; b < count; b++)
            {
                run.AddBucket(block, b);
            }

            done += count;
            await run.StoreAsync(segment, block.From + (count * segment.StepMs), ct);
        }
    }

    // Buckets are as wide as the recording interval, so each should hold one sample. Where two fell into one, the buckets
    // lie badly against the server's clock: the piece is read again twice as fine, which sets the two apart.
    private static async Task READ_SAMPLES(HistoryBlockReader blocks, HistorySegment segment, Run run, bool onGrid, CancellationToken ct)
    {
        long cursor = segment.From;
        long step = segment.StepMs;
        bool fine = false;
        while (cursor <= segment.Last)
        {
            int count = (int)Math.Min(blocks.Points, ((segment.Last - cursor) / step) + 1);
            HistoryBlock block = await blocks.ReadAsync(cursor, step, count, ct);
            int shared = block.CountShared();
            if (shared > 0 && !fine && step > 1 && step % 2 == 0)
            {
                if (onGrid)
                {
                    // Bucket edges are fixed here, so the rest of the segment stays fine if this happens all the time.
                    fine = shared > 2;
                    step = fine ? step / 2 : step;
                    block = await blocks.ReadAsync(cursor, segment.StepMs / 2, count * 2, ct);
                }
                else
                {
                    // One half bucket more moves the edges of all that follow away from the samples.
                    block = await blocks.ReadAsync(cursor, step / 2, (count * 2) + 1, ct);
                }

                shared = block.CountShared();
            }

            run.SharedBuckets += shared;
            for (int b = 0; b < block.Count; b++)
            {
                run.AddSample(block, b);
            }

            cursor = block.From + (block.Count * block.StepMs);
            await run.StoreAsync(segment, cursor, ct);
        }
    }

    // One export under way: joined rows go into the document, its bytes into the draft.
    private sealed class Run(HistoryFileInfo info, IHistoryDocument document, IFileDraft draft, HistoryExportPlan plan, long offset, Action<HistoryExportProgress>? progress)
    {
        private readonly long _started = Stopwatch.GetTimestamp();
        private readonly double _length = plan.Segments.Sum(static s => (double)(s.Last - s.From + 1));
        private readonly HistorySummarizer _summary = new(
            info.Request.Metrics, info.Request.ReadsEverySample ? plan.Samples : plan.Segments.Sum(static s => s.Buckets));

        private HistoryRowJoiner? _joiner;
        private double _before;
        private long _rows;
        private long _bytes;

        public double Done { get; private set; }

        public int SharedBuckets { get; set; }

        private HistoryRowJoiner Joiner => _joiner ??= new(info.Request, offset, (time, values) => _rows += document.AddRow(time, values));

        public void AddBucket(HistoryBlock block, int bucket)
        {
            Joiner.AddBucket(block, bucket);
            _summary.Add(block, bucket);
        }

        public void AddSample(HistoryBlock block, int bucket)
        {
            if (Joiner.AddSample(block, bucket))
            {
                _summary.Add(block, bucket);
            }
        }

        public async Task StoreAsync(HistorySegment segment, long reached, CancellationToken ct)
        {
            Done = Math.Min(1, (_before + Math.Min(reached, segment.Last + 1) - segment.From) / _length);
            if (reached > segment.Last)
            {
                _before += segment.Last - segment.From + 1;
            }

            if (document.Pending.Length >= FlushBytes)
            {
                await FLUSH();
            }

            TimeSpan elapsed = Stopwatch.GetElapsedTime(_started);
            progress?.Invoke(new HistoryExportProgress(
                Done, _rows, _bytes + document.Pending.Length, Done > 0.02 && elapsed.TotalSeconds > 1 ? elapsed * ((1 - Done) / Done) : null));
            ct.ThrowIfCancellationRequested();
        }

        public async Task<HistoryExportResult> CloseAsync(int requests, CancellationToken ct)
        {
            Joiner.Finish();
            if (_rows == 0)
            {
                throw new NoticeException(new Notice(NoticeCode.ExportEmpty));
            }

            IReadOnlyList<MetricSummary> summary = _summary.ToSummary();
            document.End(summary);
            await FLUSH();
            ct.ThrowIfCancellationRequested();
            string name = HistoryFileName.Of(info) + document.FileExtension;
            await draft.SaveAsync(name, document.ContentType);
            return new HistoryExportResult(name, _rows, _bytes, requests, SharedBuckets, summary, Stopwatch.GetElapsedTime(_started));
        }

        private async Task FLUSH()
        {
            if (document.Pending.Length > 0)
            {
                _bytes += document.Pending.Length;
                await draft.AppendAsync(document.Pending);
                document.ClearPending();
            }
        }
    }
}
