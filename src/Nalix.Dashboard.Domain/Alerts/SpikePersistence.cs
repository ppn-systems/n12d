// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Metrics;

namespace Nalix.Dashboard.Domain.Alerts;

/// <summary>
/// Tells a level that stays off its baseline from a burst that is over.
/// </summary>
/// <remarks>
/// The analysis cannot: it dates a spike to its strongest sample and finds it again as long as that is kept, and a level that
/// lasts becomes its own baseline within a few samples.
/// </remarks>
public static class SpikePersistence
{
    private const int BaselineSamples = 30;
    private const int LatestSamples = 3;

    // The share of the way from the baseline to the peak that still counts as off.
    private const double MinShare = 0.5;

    /// <summary>Gets whether the metric is still well on the side of a spike.</summary>
    /// <param name="spike">The spike.</param>
    /// <param name="history">The metric history.</param>
    /// <returns><see langword="true"/> when it is; <see langword="false"/> as well when nothing came after the spike.</returns>
    public static bool IsOngoing(DiagnosticFinding spike, MetricHistory history)
    {
        ArgumentNullException.ThrowIfNull(spike);
        ArgumentNullException.ThrowIfNull(history);
        if (history.Get(spike.Metric) is not { } series)
        {
            return false;
        }

        int peak = series.Count - 1;
        while (peak >= 0 && series.Times[peak] > spike.At)
        {
            peak--;
        }

        if (peak < 0)
        {
            return false;
        }

        double baseline = MEDIAN(series.Values, Math.Max(0, peak - BaselineSamples), peak);
        double latest = MEDIAN(series.Values, Math.Max(peak + 1, series.Count - LatestSamples), series.Count);

        // Not a number when one of them has no samples.
        double share = (latest - baseline) / (series.Values[peak] - baseline);
        return double.IsFinite(share) && share >= MinShare;
    }

    // The middle value ignores single outliers, such as the first samples of the spike itself.
    private static double MEDIAN(IReadOnlyList<double> values, int start, int end)
    {
        List<double> sorted = [];
        for (int i = start; i < end; i++)
        {
            if (double.IsFinite(values[i]))
            {
                sorted.Add(values[i]);
            }
        }

        sorted.Sort();
        return sorted.Count == 0 ? double.NaN : sorted[sorted.Count / 2];
    }
}
