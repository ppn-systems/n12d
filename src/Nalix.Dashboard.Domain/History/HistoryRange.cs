// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Domain.History;

/// <summary>
/// The time range a user asks for: the last so many hours, or two fixed ends.
/// </summary>
public sealed record HistoryRange
{
    private HistoryRange()
    {
    }

    /// <summary>Gets the length of a range that ends now, or <see langword="null"/> for a fixed range.</summary>
    public TimeSpan? Last { get; private init; }

    /// <summary>Gets the start of a fixed range, Unix milliseconds; <see langword="null"/> when not entered.</summary>
    public long? From { get; private init; }

    /// <summary>Gets the end of a fixed range, Unix milliseconds; <see langword="null"/> when not entered.</summary>
    public long? To { get; private init; }

    /// <summary>Creates a range ending now.</summary>
    /// <param name="length">The length.</param>
    /// <returns>The range.</returns>
    public static HistoryRange Ending(TimeSpan length) => new() { Last = length };

    /// <summary>Creates a fixed range, which may still be incomplete.</summary>
    /// <param name="from">The start, Unix milliseconds.</param>
    /// <param name="to">The end, Unix milliseconds.</param>
    /// <returns>The range.</returns>
    public static HistoryRange Between(long? from, long? to) => new() { From = from, To = to };

    /// <summary>
    /// Turns the range into two times, or explains why it cannot be.
    /// </summary>
    /// <param name="now">The current time, Unix milliseconds.</param>
    /// <param name="firstRecorded">The first recorded sample, if known.</param>
    /// <param name="from">The start.</param>
    /// <param name="to">The end.</param>
    /// <returns><see langword="null"/> on success, otherwise what to tell the user.</returns>
    public Notice? Resolve(long now, long? firstRecorded, out long from, out long to)
    {
        if (Last is { } length)
        {
            to = now;
            from = now - (long)length.TotalMilliseconds;

            // Trimmed to the first sample, so the buckets cover real data instead of mostly empty time.
            if (firstRecorded is { } first && first > from && first < to)
            {
                from = first;
            }

            return null;
        }

        from = From ?? 0;
        to = To ?? 0;
        return From is null || To is null ? new Notice(NoticeCode.RangeIncomplete)
            : from >= to ? new Notice(NoticeCode.RangeReversed)
            : null;
    }
}
