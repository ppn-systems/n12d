// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.History;
using Nalix.Dashboard.Domain.History.Export;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Application.History.Export;

/// <summary>
/// Reads buckets of any number of metrics, one small request after the other.
/// </summary>
/// <remarks>
/// The server silently answers with wider buckets when an answer would not fit its payload budget. Every answer is
/// checked against what was asked; a wider one teaches the real budget and is asked again in smaller pieces.
/// </remarks>
/// <param name="reader">Asks the server.</param>
/// <param name="metrics">The metric paths.</param>
/// <param name="pause">Waits between two requests, so that live samples and other clients get their turn.</param>
internal sealed class HistoryBlockReader(IHistoryReader reader, IReadOnlyList<string> metrics, Func<TimeSpan, CancellationToken, Task> pause)
{
    private const int Attempts = 3;
    private static readonly TimeSpan s_shortestPause = TimeSpan.FromMilliseconds(15);
    private static readonly TimeSpan s_longestPause = TimeSpan.FromSeconds(1);

    private readonly HistoryPieces _pieces = HistoryPieces.For(metrics, HistoryPayload.DefaultBudget);
    private int _budget = HistoryPayload.DefaultBudget;

    /// <summary>Gets the number of buckets one round of requests fills.</summary>
    public int Points => _pieces.Points;

    /// <summary>Gets the number of requests sent.</summary>
    public int Requests { get; private set; }

    /// <summary>Reads consecutive buckets.</summary>
    /// <param name="from">The start of the first bucket, Unix milliseconds.</param>
    /// <param name="step">The bucket width.</param>
    /// <param name="count">The number of buckets.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The buckets.</returns>
    public async Task<HistoryBlock> ReadAsync(long from, long step, int count, CancellationToken ct)
    {
        double[][] average = new double[metrics.Count][];
        double[][] maximum = new double[metrics.Count][];
        for (int m = 0; m < metrics.Count; m++)
        {
            average[m] = new double[count];
            maximum[m] = new double[count];
            Array.Fill(average[m], double.NaN);
            Array.Fill(maximum[m], double.NaN);
        }

        int offset = 0;
        foreach (IReadOnlyList<string> group in _pieces.Groups)
        {
            await READ_GROUP(group, from, step, count, average.AsMemory(offset, group.Count), maximum.AsMemory(offset, group.Count), ct);
            offset += group.Count;
        }

        return new HistoryBlock(from, step, average, maximum);
    }

    private async Task READ_GROUP(
        IReadOnlyList<string> group, long from, long step, int count, Memory<double[]> average, Memory<double[]> maximum, CancellationToken ct)
    {
        int nameBytes = HistoryPayload.NameBytes(group);
        int done = 0;
        while (done < count)
        {
            // The server never uses fewer than two buckets, so a single one is asked for with its neighbour.
            int take = Math.Min(HistoryPayload.FitPoints(group.Count, nameBytes, _budget), count - done);
            int ask = Math.Max(2, take);
            long start = from + (done * step);
            HistorySeries series = await ASK(start, start + (ask * step) - 1, ask, group, ct);
            if (series.StepMs > step)
            {
                int budget = HistoryPayload.BudgetFor(series.Times.Length, group.Count, nameBytes);
                _budget = budget < _budget ? budget : throw MISMATCH();
                continue;
            }

            if (series.StepMs != step || series.Times.Length != ask || series.Times[0] != start)
            {
                throw MISMATCH();
            }

            for (int m = 0; m < group.Count; m++)
            {
                if (series.Metrics.FirstOrDefault(x => x.Name == group[m]) is { } metric)
                {
                    metric.Average.AsSpan(0, take).CopyTo(average.Span[m].AsSpan(done));
                    metric.Maximum.AsSpan(0, take).CopyTo(maximum.Span[m].AsSpan(done));
                }
            }

            done += take;
        }
    }

    // One slow answer in a few hundred should not cost the whole file, so only that is tried again.
    private async Task<HistorySeries> ASK(long from, long to, int points, IReadOnlyList<string> group, CancellationToken ct)
    {
        for (int attempt = 1; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            Requests++;
            long started = Stopwatch.GetTimestamp();
            try
            {
                HistorySeries series = await reader.GetHistoryAsync(from, to, points, group, ct);
                await REST(Stopwatch.GetElapsedTime(started), ct);
                return series;
            }
            catch (TimeoutException) when (attempt < Attempts)
            {
                await REST(Stopwatch.GetElapsedTime(started), ct);
            }
        }
    }

    // Half of what the answer took: the server and the line are free for at least a third of the time.
    private Task REST(TimeSpan busy, CancellationToken ct)
        => pause(TimeSpan.FromTicks(Math.Clamp(busy.Ticks / 2, s_shortestPause.Ticks, s_longestPause.Ticks)), ct);

    private static NoticeException MISMATCH() => new(new Notice(NoticeCode.ExportMismatch));
}
