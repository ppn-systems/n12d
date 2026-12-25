// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Controls;
using Nalix.Dashboard.Domain.Metrics;

namespace Nalix.Dashboard.Pages.Shared;

/// <summary>
/// Cuts metric series down to the time window a page charts.
/// </summary>
public static class ChartWindow
{
    /// <summary>
    /// Builds a chart series holding only the samples newer than <paramref name="windowSeconds"/>.
    /// </summary>
    /// <param name="series">The source series, or <see langword="null"/>.</param>
    /// <param name="name">The legend name.</param>
    /// <param name="slot">The chart palette slot (1–7).</param>
    /// <param name="windowSeconds">The window; 0 keeps every sample.</param>
    /// <returns>The chart series, or <see langword="null"/> when there is no data.</returns>
    public static UiChartSeries? Slice(MetricSeries? series, string name, int slot, int windowSeconds)
    {
        if (series is null || series.Count == 0)
        {
            return null;
        }

        return CUT(series, name, slot, windowSeconds, series.LatestTime);
    }

    /// <summary>
    /// Builds a chart series that ends now: where the latest value is not current, the line stops at it and there is
    /// nothing to read after it.
    /// </summary>
    /// <param name="series">The source series, or <see langword="null"/>.</param>
    /// <param name="name">The legend name.</param>
    /// <param name="slot">The chart palette slot (1–7).</param>
    /// <param name="windowSeconds">The window; 0 keeps every sample.</param>
    /// <param name="now">The time of the latest sample, Unix milliseconds.</param>
    /// <param name="isCurrent">Whether the latest value of the series is the one of now.</param>
    /// <returns>The chart series; when not current, its last sample is a NaN at <paramref name="now"/>.</returns>
    public static UiChartSeries SliceUpTo(MetricSeries? series, string name, int slot, int windowSeconds, long now, bool isCurrent)
    {
        // A current value may be older than the latest sample: a section nobody watches is not in every one.
        if (isCurrent && series is { Count: > 0 })
        {
            return CUT(series, name, slot, windowSeconds, series.LatestTime);
        }

        UiChartSeries cut = CUT(series, name, slot, windowSeconds, now);
        long[] times = [.. cut.Times.Span, now];
        double[] values = [.. cut.Values.Span, double.NaN];
        int[] breaks = [.. cut.Breaks.Span, cut.Times.Length];
        return cut with { Times = times, Values = values, Breaks = breaks, IsCurrent = false };
    }

    /// <summary>Builds a chart series of how fast a counter grows that ends now.</summary>
    /// <param name="rate">The rate.</param>
    /// <param name="name">The legend name.</param>
    /// <param name="slot">The chart palette slot (1–7).</param>
    /// <param name="windowSeconds">The window; 0 keeps every sample.</param>
    /// <param name="now">The time of the latest sample, Unix milliseconds.</param>
    /// <returns>The chart series, in the unit <see cref="MetricText.RateText"/> writes.</returns>
    public static UiChartSeries SliceUpTo(CounterRate rate, string name, int slot, int windowSeconds, long now)
    {
        ArgumentNullException.ThrowIfNull(rate);
        return PACE(rate, SliceUpTo(rate.PerSecond, name, slot, windowSeconds, now, rate.IsCurrent));
    }

    /// <summary>
    /// Builds a chart series of how fast a counter grows, in the unit <see cref="MetricText.RateText"/> writes.
    /// </summary>
    /// <param name="rate">The rate.</param>
    /// <param name="name">The legend name.</param>
    /// <param name="slot">The chart palette slot (1–7).</param>
    /// <param name="windowSeconds">The window; 0 keeps every sample.</param>
    /// <returns>The chart series; empty while the counter was not watched for long enough.</returns>
    public static UiChartSeries Slice(CounterRate rate, string name, int slot, int windowSeconds)
    {
        ArgumentNullException.ThrowIfNull(rate);
        UiChartSeries series = Slice(rate.PerSecond, name, slot, windowSeconds) ?? new UiChartSeries(name, default, default, UiTone.Accent, slot);
        return PACE(rate, series with { IsCurrent = rate.IsCurrent });
    }

    private static UiChartSeries PACE(CounterRate rate, UiChartSeries series)
    {
        if (!rate.IsSlow)
        {
            return series;
        }

        // Scaled here and not by the formatter, so that the axis ends on a round number of events a minute.
        double[] perMinute = series.Values.ToArray();
        for (int i = 0; i < perMinute.Length; i++)
        {
            perMinute[i] *= 60;
        }

        return series with { Values = perMinute };
    }

    // The samples within the window that ends at a moment.
    private static UiChartSeries CUT(MetricSeries? series, string name, int slot, int windowSeconds, long end)
    {
        long cutoff = windowSeconds <= 0 ? long.MinValue : end - (windowSeconds * 1000L);
        (long[] times, double[] values) = series?.Since(cutoff) ?? ([], []);
        return new UiChartSeries(name, times, values, UiTone.Accent, slot) { Breaks = series?.BreaksSince(cutoff) ?? [] };
    }
}
