// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// What a counter has gained over its kept samples, across restarts of the server.
/// </summary>
/// <remarks>
/// It adds up the increases between neighbouring samples. A total that fell because the server restarted adds what it has
/// counted since; any other fall adds nothing, because some totals of older servers fall without a restart. The sum at each
/// sample is kept, so a sample is looked at once, however long the history is.
/// </remarks>
internal sealed class CounterGrowth(MetricSeries total)
{
    private readonly MetricSeries _sums = new(total.Path, total.Capacity);
    private double _sum;
    private long _next;

    /// <summary>Takes in the totals recorded since the last call.</summary>
    /// <param name="uptime">How long the server had been running at each sample, or <see langword="null"/>.</param>
    /// <returns>The growth from the oldest kept sample to the latest.</returns>
    public double Update(MetricSeries? uptime)
    {
        long oldest = total.Added - total.Count;
        for (_next = Math.Max(_next, oldest); _next < total.Added; _next++)
        {
            (long time, double value) = total.At(_next);
            if (_next > oldest)
            {
                (long since, double before) = total.At(_next - 1);
                _sum += value >= before ? value - before : RESTARTED(uptime, since, time) ? value : 0;
            }

            _sums.Add(time, _sum);
        }

        return _sum - _sums.Values[_sums.Count - total.Count];
    }

    // The uptime may have been sampled more often than the total, so every sample in between counts.
    private static bool RESTARTED(MetricSeries? uptime, long since, long until)
    {
        if (uptime is null)
        {
            return false;
        }

        for (int i = uptime.IndexOf(since) + 1; i < uptime.Count && uptime.Times[i] <= until; i++)
        {
            if (uptime.Values[i] < uptime.Values[i - 1])
            {
                return true;
            }
        }

        return false;
    }
}
