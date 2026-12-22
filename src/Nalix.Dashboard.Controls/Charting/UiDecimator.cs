// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Controls.Charting;

/// <summary>
/// Picks which samples of a long series to draw.
/// </summary>
public static class UiDecimator
{
    /// <summary>
    /// Keeps the lowest and highest sample of each bucket, so a one-sample spike is never lost.
    /// </summary>
    /// <param name="values">The values; non-finite ones are skipped.</param>
    /// <param name="count">How many values to read.</param>
    /// <param name="maxPoints">The most indices to pick.</param>
    /// <param name="picked">Cleared, then receives ascending indices.</param>
    public static void Pick(IReadOnlyList<double> values, int count, int maxPoints, List<int> picked)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(picked);
        picked.Clear();

        if (count <= maxPoints)
        {
            for (int i = 0; i < count; i++)
            {
                if (double.IsFinite(values[i]))
                {
                    picked.Add(i);
                }
            }

            return;
        }

        int buckets = Math.Max(1, maxPoints / 2);
        for (int b = 0; b < buckets; b++)
        {
            int low = -1;
            int high = -1;
            double lowValue = double.PositiveInfinity;
            double highValue = double.NegativeInfinity;
            int end = (int)((long)(b + 1) * count / buckets);
            for (int i = (int)((long)b * count / buckets); i < end; i++)
            {
                double value = values[i];
                if (!double.IsFinite(value))
                {
                    continue;
                }

                if (value < lowValue)
                {
                    lowValue = value;
                    low = i;
                }

                if (value > highValue)
                {
                    highValue = value;
                    high = i;
                }
            }

            if (low < 0)
            {
                continue;
            }

            picked.Add(Math.Min(low, high));
            if (low != high)
            {
                picked.Add(Math.Max(low, high));
            }
        }
    }
}
