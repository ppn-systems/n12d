// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Alerts;

/// <summary>
/// Knows when the samples are too few, or too soon after a gap, to trust what stands out in them.
/// </summary>
/// <param name="samples">The samples it takes to settle.</param>
/// <param name="gap">A pause between samples that counts as a gap.</param>
public sealed class SettlingPeriod(int samples, TimeSpan gap)
{
    // With a long interval, a few missing samples are what counts.
    private const double GapSteps = 3.0;

    private long _count;
    private long _at;
    private long _settledAt = samples;

    /// <summary>Takes note of the latest sample.</summary>
    /// <param name="count">The number of samples since connecting.</param>
    /// <param name="sampledAt">Its time in Unix milliseconds.</param>
    /// <param name="intervalMs">The usual time between samples.</param>
    /// <returns><see langword="true"/> while settling.</returns>
    public bool Observe(long count, long sampledAt, int intervalMs)
    {
        if (count < _count)
        {
            // Connected again.
            _settledAt = samples;
        }
        else if (sampledAt - _at > Math.Max(gap.TotalMilliseconds, GapSteps * intervalMs))
        {
            _settledAt = count + samples;
        }

        _count = count;
        _at = sampledAt;
        return count <= _settledAt;
    }

    /// <summary>Starts with the samples there are.</summary>
    /// <param name="count">The number of samples since connecting.</param>
    /// <param name="sampledAt">The time of the latest one in Unix milliseconds.</param>
    public void Restart(long count, long sampledAt)
    {
        _count = count;
        _at = sampledAt;
        _settledAt = samples;
    }
}
