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
/// Nothing is saved unless every piece arrived. Times are never made up: a stretch without samples has no rows when every
/// sample is exported, and empty cells on the regular grid of averages.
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
        Run run = new(info, progress);
        try
        {
            // Read again: the server has recorded more since the page was opened.
            HistoryCatalog catalog = await reader.GetHistoryCatalogAsync(request.From, request.To, ct);
            long offset = (long)info.Zone.GetUtcOffset(DateTimeOffset.FromUnixTimeMilliseconds(request.From)).TotalMilliseconds;
            HistoryExportPlan plan = HistoryExportPlan.Create(catalog, request, offset);
            if (plan.Rows == 0 || request.Metrics.Count == 0)
            {
                throw new NoticeException(new Notice(NoticeCode.ExportEmpty));
            }

            if (request.Format == HistoryFileFormat.Excel && plan.ExceedsSpreadsheet)
            {
                throw new NoticeException(new Notice(NoticeCode.ExportTooLong, HistoryExportRequest.SpreadsheetRows));
            }

            bool probe = request.ReadsEverySample && !request.Metrics.Contains(ProbeMetric) && catalog.Metrics.Contains(ProbeMetric);
            HistoryBlockReader blocks = new(reader, probe ? [.. request.Metrics, ProbeMetric] : request.Metrics, pause ?? Task.Delay);

            await using IFileDraft draft = await files.BeginAsync();
            using IHistoryDocument document = documents.Create(info);
            run.Open(document, draft, plan, offset);
            foreach (HistorySegment segment in plan.Segments)
            {
                await (request.ReadsEverySample ? READ_SAMPLES(blocks, segment, run, ct) : READ_BUCKETS(blocks, segment, run, ct));
            }

            return await run.CloseAsync(blocks.Requests, ct);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException && !ct.IsCancellationRequested)
        {
            // A request that was cancelled, but not by the user, lost its connection. So did one that finds none any more.
            Notice why = ex is OperationCanceledException ? new Notice(NoticeCode.AnswerLost) : Notice.From(ex);
            why = why.Code == NoticeCode.NotConnected ? new Notice(NoticeCode.AnswerLost) : why;
            throw new NoticeException(
                why.Code is NoticeCode.ExportEmpty or NoticeCode.ExportTooLong ? why : new Notice(NoticeCode.ExportFailed, (int)(run.Done * 100), why));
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
    private static async Task READ_SAMPLES(HistoryBlockReader blocks, HistorySegment segment, Run run, CancellationToken ct)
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
                if (run.OnGrid)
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

    // The state of one export: rows on their way into the file, the summary and the progress.
    private sealed class Run(HistoryFileInfo info, Action<HistoryExportProgress>? progress)
    {
        private readonly HistoryExportRequest _request = info.Request;
        private readonly long _started = Stopwatch.GetTimestamp();
        private readonly double[] _row = new double[info.Request.Metrics.Count * info.Request.Stats.Count];
        private readonly double[] _sum = new double[info.Request.Metrics.Count];
        private readonly int[] _count = new int[info.Request.Metrics.Count];
        private readonly double[] _low = new double[info.Request.Metrics.Count];
        private readonly double[] _high = new double[info.Request.Metrics.Count];
        private MetricSummarizer[] _summary = [];
        private IHistoryDocument _document = default!;
        private IFileDraft _draft = default!;
        private double _length;
        private double _before;
        private long _offset;
        private long _bucket = long.MinValue;
        private long _nextRow = long.MinValue;
        private long _lastTime = long.MinValue;
        private long _rows;
        private long _bytes;

        public double Done { get; private set; }

        public int SharedBuckets { get; set; }

        /// <summary>Whether samples are gathered into buckets on the clock.</summary>
        public bool OnGrid => !_request.EverySample;

        public void Open(IHistoryDocument document, IFileDraft draft, HistoryExportPlan plan, long offset)
        {
            _document = document;
            _draft = draft;
            _offset = offset;
            _length = plan.Segments.Sum(static s => (double)(s.Last - s.From + 1));
            long numbers = _request.ReadsEverySample ? plan.Samples : plan.Segments.Sum(static s => s.Buckets);
            _summary = [.. _request.Metrics.Select(m => new MetricSummarizer(m, numbers))];
            document.Begin();
        }

        // An averaged bucket as the server sent it.
        public void AddBucket(HistoryBlock block, int bucket)
        {
            for (int m = 0; m < _request.Metrics.Count; m++)
            {
                double average = block.Average[m][bucket];
                double maximum = block.Maximum[m][bucket];
                _row[m * 2] = average;
                _row[(m * 2) + 1] = maximum;
                _summary[m].Add(average, maximum);
            }

            WRITE_GRID_ROW(block.From + (bucket * block.StepMs));
        }

        // One sample: a row of its own, or a part of the bucket it falls into.
        public void AddSample(HistoryBlock block, int bucket)
        {
            if (!block.HasData(bucket))
            {
                return;
            }

            long start = block.From + (bucket * block.StepMs);
            long middle = start + (block.StepMs / 2);
            if (OnGrid)
            {
                long wide = HistoryStep.Start(start, _request.StepMs, _offset);
                if (wide != _bucket)
                {
                    FINISH_BUCKET();
                    _bucket = wide;
                }
            }
            else if (middle < _request.From || middle > _request.To || middle <= _lastTime)
            {
                return;
            }

            for (int m = 0; m < _request.Metrics.Count; m++)
            {
                double value = block.Average[m][bucket];
                double highest = block.Maximum[m][bucket];
                _summary[m].Add(value, highest);
                if (!OnGrid)
                {
                    _row[m] = value;
                }
                else if (!double.IsNaN(value))
                {
                    _low[m] = _count[m] == 0 ? value : Math.Min(_low[m], value);
                    _high[m] = _count[m] == 0 ? highest : Math.Max(_high[m], highest);
                    _sum[m] += value;
                    _count[m]++;
                }
            }

            if (!OnGrid)
            {
                _rows += _document.AddRow(middle, _row);
                _lastTime = middle;
            }
        }

        public async Task StoreAsync(HistorySegment segment, long reached, CancellationToken ct)
        {
            Done = Math.Min(1, (_before + Math.Min(reached, segment.Last + 1) - segment.From) / _length);
            if (reached > segment.Last)
            {
                _before += segment.Last - segment.From + 1;
            }

            if (_document.Pending.Length >= FlushBytes)
            {
                await FLUSH();
            }

            TimeSpan elapsed = Stopwatch.GetElapsedTime(_started);
            progress?.Invoke(new HistoryExportProgress(
                Done, _rows, _bytes + _document.Pending.Length, Done > 0.02 && elapsed.TotalSeconds > 1 ? elapsed * ((1 - Done) / Done) : null));
            ct.ThrowIfCancellationRequested();
        }

        public async Task<HistoryExportResult> CloseAsync(int requests, CancellationToken ct)
        {
            FINISH_BUCKET();
            if (_rows == 0)
            {
                throw new NoticeException(new Notice(NoticeCode.ExportEmpty));
            }

            MetricSummary[] summary = [.. _summary.Select(static s => s.ToSummary())];
            _document.End(summary);
            await FLUSH();
            ct.ThrowIfCancellationRequested();
            string name = HistoryFileName.Of(info) + _document.FileExtension;
            await _draft.SaveAsync(name, _document.ContentType);
            return new HistoryExportResult(name, _rows, _bytes, requests, SharedBuckets, summary, Stopwatch.GetElapsedTime(_started));
        }

        private void FINISH_BUCKET()
        {
            if (_bucket == long.MinValue)
            {
                return;
            }

            for (int m = 0; m < _request.Metrics.Count; m++)
            {
                bool any = _count[m] > 0;
                _row[m * 3] = any ? ROUND(_sum[m] / _count[m]) : double.NaN;
                _row[(m * 3) + 1] = any ? _low[m] : double.NaN;
                _row[(m * 3) + 2] = any ? _high[m] : double.NaN;
                _sum[m] = 0;
                _count[m] = 0;
            }

            WRITE_GRID_ROW(_bucket);
            _bucket = long.MinValue;
        }

        // The server keeps numbers with 7 digits; more in an average would only look precise.
        private static double ROUND(double value)
            => double.Parse(((float)value).ToString("R", System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture);

        // Keeps the grid regular: buckets skipped because no day file covers them become empty rows.
        private void WRITE_GRID_ROW(long start)
        {
            if (_nextRow != long.MinValue && _nextRow < start)
            {
                double[] empty = new double[_row.Length];
                Array.Fill(empty, double.NaN);
                for (; _nextRow < start; _nextRow += _request.StepMs)
                {
                    _rows += _document.AddRow(_nextRow, empty);
                }
            }

            _rows += _document.AddRow(start, _row);
            _nextRow = start + _request.StepMs;
        }

        private async Task FLUSH()
        {
            if (_document.Pending.Length > 0)
            {
                _bytes += _document.Pending.Length;
                await _draft.AppendAsync(_document.Pending);
                _document.ClearPending();
            }
        }
    }
}
