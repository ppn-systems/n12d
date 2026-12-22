// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.History;

namespace Nalix.Dashboard.Application.History.Export;

/// <summary>
/// The days a person can pick: dates on the local calendar, although the server keeps one file per UTC day.
/// </summary>
public static class RecordedDates
{
    /// <summary>Lists the local dates that have samples.</summary>
    /// <param name="catalog">What is recorded.</param>
    /// <param name="zone">The local time zone.</param>
    /// <returns>The dates, oldest first.</returns>
    public static IReadOnlyList<DateOnly> Of(HistoryCatalog catalog, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        SortedSet<DateOnly> dates = [];
        foreach (HistoryDay day in catalog.Days.Where(static d => d.Samples > 0))
        {
            // A UTC day touches at most two local ones, and both ends of the file are samples.
            _ = dates.Add(DATE(day.From, zone));
            _ = dates.Add(DATE(day.To, zone));
        }

        return [.. dates];
    }

    /// <summary>Gets when a date starts.</summary>
    /// <param name="date">The local date.</param>
    /// <param name="zone">The local time zone.</param>
    /// <returns>Its first moment, Unix milliseconds.</returns>
    public static long Start(DateOnly date, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        DateTime midnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);

        // Where the clock is set forward at midnight, the day starts an hour later.
        while (zone.IsInvalidTime(midnight))
        {
            midnight = midnight.AddMinutes(30);
        }

        return new DateTimeOffset(midnight, zone.GetUtcOffset(midnight)).ToUnixTimeMilliseconds();
    }

    private static DateOnly DATE(long time, TimeZoneInfo zone)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(time), zone).DateTime);
}
