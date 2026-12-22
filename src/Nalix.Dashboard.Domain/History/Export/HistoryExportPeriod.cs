// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Domain.History.Export;

/// <summary>
/// The period a person exports: the range on screen, the last recorded days, or one day to another.
/// </summary>
public sealed record HistoryExportPeriod
{
    private static readonly int[] s_lengths = [2, 3, 5, 7, 14, 30, 60, 90];

    private HistoryExportPeriod()
    {
    }

    /// <summary>Gets the range on screen.</summary>
    public static HistoryExportPeriod OnScreen { get; } = new();

    /// <summary>Gets the number of last days, if that was chosen.</summary>
    public int? Days { get; private init; }

    /// <summary>Gets the first date, if two were chosen.</summary>
    public DateOnly? First { get; private init; }

    /// <summary>Gets the last date, included, if two were chosen.</summary>
    public DateOnly? Last { get; private init; }

    /// <summary>Creates the period of the last recorded days.</summary>
    /// <param name="days">How many.</param>
    /// <returns>The period.</returns>
    public static HistoryExportPeriod LastDays(int days) => new() { Days = days };

    /// <summary>Creates a period from one date to another.</summary>
    /// <param name="first">The first date.</param>
    /// <param name="last">The last date, included.</param>
    /// <returns>The period.</returns>
    public static HistoryExportPeriod Between(DateOnly first, DateOnly last) => new() { First = first, Last = last };

    /// <summary>Lists the numbers of days worth offering.</summary>
    /// <param name="recorded">The recorded dates, oldest first.</param>
    /// <param name="today">The current date.</param>
    /// <returns>1 only when today is recorded, a few lengths, and all days.</returns>
    public static IReadOnlyList<int> Offer(IReadOnlyList<DateOnly> recorded, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        return [.. recorded.Contains(today) ? new[] { 1 } : [], .. s_lengths.Where(n => n < recorded.Count), .. recorded.Count > 1 ? new[] { recorded.Count } : []];
    }

    /// <summary>Turns the period into two times, or explains why it cannot be.</summary>
    /// <param name="catalog">What is recorded.</param>
    /// <param name="screen">The range on screen.</param>
    /// <param name="now">The current time, Unix milliseconds.</param>
    /// <param name="zone">The local time zone.</param>
    /// <param name="from">The start.</param>
    /// <param name="to">The end.</param>
    /// <returns><see langword="null"/> on success, otherwise what to tell the user.</returns>
    public Notice? Resolve(HistoryCatalog catalog, HistoryRange screen, long now, TimeZoneInfo zone, out long from, out long to)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(screen);
        if (this == OnScreen)
        {
            Notice? wrong = screen.Resolve(now, catalog.Days.Count > 0 ? catalog.Days[0].From : null, out from, out to);
            to = Math.Min(to, now);
            return wrong ?? (from >= to ? new Notice(NoticeCode.ExportEmpty) : null);
        }

        from = to = now;
        IReadOnlyList<DateOnly> recorded = RecordedDates.Of(catalog, zone);
        if (recorded.Count == 0)
        {
            return new Notice(NoticeCode.ExportEmpty);
        }

        DateOnly first = First ?? recorded[^Math.Clamp(Days ?? 1, 1, recorded.Count)];
        DateOnly last = Last ?? recorded[^1];
        from = RecordedDates.Start(first, zone);
        to = RecordedDates.Start(last.AddDays(1), zone) - 1;
        return from >= to ? new Notice(NoticeCode.RangeReversed) : null;
    }
}
