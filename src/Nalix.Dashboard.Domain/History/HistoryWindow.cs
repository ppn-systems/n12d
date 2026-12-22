// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.History;

/// <summary>
/// The buckets to ask the server for, so that a range is covered by whole ones of a round length that start on the clock.
/// </summary>
/// <param name="Start">The start of the first bucket, Unix milliseconds.</param>
/// <param name="StepMs">The width of a bucket.</param>
/// <param name="Points">The number of buckets.</param>
public sealed record HistoryWindow(long Start, long StepMs, int Points)
{
    /// <summary>Gets the last millisecond of the last bucket.</summary>
    public long End => Start + (Points * StepMs) - 1;

    /// <summary>Covers a range. It grows to whole buckets, and there are no more of them than one answer holds, or the server would pick an odd length of its own.</summary>
    /// <param name="from">The start of the range, Unix milliseconds.</param>
    /// <param name="to">Its end.</param>
    /// <param name="intervalMs">The recording interval.</param>
    /// <param name="metrics">The metrics asked for together.</param>
    /// <param name="maxPoints">The most buckets worth having.</param>
    /// <param name="offsetMs">The offset from UTC at the start of the range.</param>
    /// <returns>The buckets.</returns>
    public static HistoryWindow Cover(long from, long to, long intervalMs, IReadOnlyList<string> metrics, int maxPoints, long offsetMs)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        int fit = HistoryPayload.FitPoints(metrics.Count, HistoryPayload.NameBytes(metrics), HistoryPayload.DefaultBudget);
        long step = HistoryStep.For(to - from, Math.Max(1, intervalMs), Math.Min(maxPoints, fit));
        long start = Math.Max(0, HistoryStep.Start(from, step, offsetMs));
        return new HistoryWindow(start, step, (int)Math.Max(2, ((to - start) / step) + 1));
    }
}
