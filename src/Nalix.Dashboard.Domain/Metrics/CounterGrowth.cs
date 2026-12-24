// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// What a counter has gained over its kept samples, across restarts of the server.
/// </summary>
/// <remarks>
/// It adds up what was counted between neighbouring samples. With a restart between them that is the new total, higher or
/// lower than the old one, because a counter starts at 0. Without one it is the increase, and a fall adds nothing, because
/// some totals of older servers fall without a restart. The sum at each sample is kept, so a sample is looked at once,
/// however long the history is.
/// </remarks>
internal sealed class CounterGrowth(MetricSeries total, ServerRestarts restarts)
{
    private readonly MetricSeries _sums = new(total.Path, total.Capacity);
    private double _sum;
    private long _next;

    /// <summary>Takes in the totals recorded since the last call.</summary>
    /// <returns>The growth from the oldest kept sample to the latest.</returns>
    public double Update()
    {
        long oldest = total.Added - total.Count;
        for (_next = Math.Max(_next, oldest); _next < total.Added; _next++)
        {
            (long time, double value) = total.At(_next);
            if (_next > oldest)
            {
                (long since, double before) = total.At(_next - 1);
                _sum += restarts.Between(since, time) ? value : Math.Max(0, value - before);
            }

            _sums.Add(time, _sum);
        }

        return _sum - _sums.Values[_sums.Count - total.Count];
    }
}
