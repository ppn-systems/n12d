// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Application.History.Export;

/// <summary>
/// Consecutive buckets of every metric of an export.
/// </summary>
/// <param name="From">The start of the first bucket, Unix milliseconds.</param>
/// <param name="StepMs">The bucket width.</param>
/// <param name="Average">The averages, by metric and bucket; NaN where nothing was recorded.</param>
/// <param name="Maximum">The maxima, by metric and bucket.</param>
internal sealed record HistoryBlock(long From, long StepMs, double[][] Average, double[][] Maximum)
{
    /// <summary>Gets the number of buckets.</summary>
    public int Count => Average.Length == 0 ? 0 : Average[0].Length;

    /// <summary>Counts the buckets that hold samples of different value, so more than one.</summary>
    /// <returns>The number.</returns>
    public int CountShared()
    {
        int shared = 0;
        for (int b = 0; b < Count; b++)
        {
            for (int m = 0; m < Average.Length; m++)
            {
                if (Average[m][b] < Maximum[m][b])
                {
                    shared++;
                    break;
                }
            }
        }

        return shared;
    }

    /// <summary>Tells whether anything was recorded in a bucket.</summary>
    /// <param name="bucket">The bucket.</param>
    /// <returns><see langword="true"/> when some metric has a number.</returns>
    public bool HasData(int bucket)
    {
        foreach (double[] metric in Average)
        {
            if (!double.IsNaN(metric[bucket]))
            {
                return true;
            }
        }

        return false;
    }
}
