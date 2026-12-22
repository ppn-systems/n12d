// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.History;

/// <summary>
/// Bucket widths that read well, starting at round clock times.
/// </summary>
public static class HistoryStep
{
    private const long Second = 1000;
    private const long Minute = 60 * Second;
    private const long Hour = 60 * Minute;

    private static readonly long[] s_round =
    [
        Second, 2 * Second, 5 * Second, 10 * Second, 15 * Second, 20 * Second, 30 * Second,
        Minute, 2 * Minute, 5 * Minute, 10 * Minute, 15 * Minute, 20 * Minute, 30 * Minute,
        Hour, 2 * Hour, 3 * Hour, 6 * Hour, 12 * Hour, 24 * Hour,
    ];

    /// <summary>Gets the finest round width that covers a range with at most so many buckets.</summary>
    /// <param name="length">The length of the range in milliseconds.</param>
    /// <param name="intervalMs">The recording interval; finer buckets would only come back empty.</param>
    /// <param name="maxPoints">The most buckets.</param>
    /// <returns>The width in milliseconds.</returns>
    public static long For(long length, long intervalMs, int maxPoints)
    {
        // Rounding both ends out to whole buckets adds up to two.
        long room = Math.Max(1, maxPoints - 2);
        long least = Math.Max(intervalMs, (length + room - 1) / room);
        foreach (long step in s_round)
        {
            if (step >= least)
            {
                return step;
            }
        }

        long day = s_round[^1];
        return (least + day - 1) / day * day;
    }

    /// <summary>Gets the start of the bucket that holds a time.</summary>
    /// <param name="time">The time, Unix milliseconds.</param>
    /// <param name="step">The bucket width.</param>
    /// <param name="offsetMs">The offset from UTC, so that hours and days start on the local clock.</param>
    /// <returns>The start, Unix milliseconds.</returns>
    public static long Start(long time, long step, long offsetMs)
    {
        long local = time + offsetMs;
        long into = local % step;
        return local - (into < 0 ? into + step : into) - offsetMs;
    }
}
