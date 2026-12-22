// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Statistics;

namespace Nalix.Dashboard.Domain.History;

/// <summary>
/// Finds the stretches in which a server recorded nothing, for example because it was not running.
/// </summary>
public static class HistoryGaps
{
    // As for live samples: a gap is clearly longer than the time that normally lies between two values.
    private const double MissedValues = 3;

    /// <summary>Finds the gaps of a recorded metric.</summary>
    /// <param name="times">The bucket times, ascending.</param>
    /// <param name="values">The bucket values; NaN where nothing was recorded.</param>
    /// <returns>The index of each value that follows a gap, ascending.</returns>
    public static int[] Find(ReadOnlySpan<long> times, ReadOnlySpan<double> values)
    {
        int count = Math.Min(times.Length, values.Length);
        List<int> recorded = [];
        for (int i = 0; i < count; i++)
        {
            if (double.IsFinite(values[i]))
            {
                recorded.Add(i);
            }
        }

        if (recorded.Count < 3)
        {
            return [];
        }

        // Recording may be slower than the buckets are short, so the usual distance is measured and not assumed.
        double[] distances = new double[recorded.Count - 1];
        for (int i = 0; i < distances.Length; i++)
        {
            distances[i] = times[recorded[i + 1]] - times[recorded[i]];
        }

        double limit = SeriesMath.Median(distances) * MissedValues;
        List<int> gaps = [];
        for (int i = 0; i < distances.Length; i++)
        {
            if (distances[i] > limit)
            {
                gaps.Add(recorded[i + 1]);
            }
        }

        return [.. gaps];
    }
}
