// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.History;

/// <summary>
/// Minimum, average and maximum of one recorded metric over a range.
/// </summary>
/// <param name="Minimum">The lowest bucket average.</param>
/// <param name="Average">The mean of the bucket averages.</param>
/// <param name="Maximum">The highest value recorded.</param>
/// <param name="MaximumAt">The time of the bucket holding <paramref name="Maximum"/>, Unix milliseconds.</param>
public sealed record HistorySummary(double Minimum, double Average, double Maximum, long MaximumAt)
{
    /// <summary>Summarizes a metric, skipping empty buckets.</summary>
    /// <param name="times">The bucket times.</param>
    /// <param name="metric">The metric.</param>
    /// <returns>The summary, or <see langword="null"/> when every bucket is empty.</returns>
    public static HistorySummary? Of(long[] times, HistoryMetric metric)
    {
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(metric);

        double low = double.PositiveInfinity;
        double high = double.NegativeInfinity;
        double sum = 0;
        int filled = 0;
        long highAt = 0;
        for (int i = 0; i < Math.Min(times.Length, metric.Average.Length); i++)
        {
            double average = metric.Average[i];
            if (!double.IsFinite(average))
            {
                continue;
            }

            filled++;
            sum += average;
            low = Math.Min(low, average);
            double peak = i < metric.Maximum.Length && double.IsFinite(metric.Maximum[i]) ? metric.Maximum[i] : average;
            if (peak > high)
            {
                high = peak;
                highAt = times[i];
            }
        }

        return filled == 0 ? null : new HistorySummary(low, sum / filled, high, highAt);
    }
}
