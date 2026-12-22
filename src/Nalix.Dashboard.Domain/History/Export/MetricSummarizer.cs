// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.History.Export;

/// <summary>
/// Works out a <see cref="MetricSummary"/> while the numbers pass by.
/// </summary>
/// <remarks>
/// The 95th percentile is exact although only the highest twentieth of the numbers is kept: it is the lowest of them.
/// </remarks>
/// <param name="path">The metric path.</param>
/// <param name="capacity">The most numbers that will come.</param>
public sealed class MetricSummarizer(string path, long capacity)
{
    private const double Rank = 0.95;

    // A binary heap with the lowest kept number first.
    private readonly double[] _top = new double[(int)((Math.Max(1, capacity) - 1) * (1 - Rank)) + 3];
    private int _kept;
    private long _count;
    private double _sum;
    private double _low = double.PositiveInfinity;
    private double _high = double.NegativeInfinity;

    /// <summary>Adds a number; NaN is skipped.</summary>
    /// <param name="value">The number.</param>
    /// <param name="maximum">The highest sample behind it.</param>
    public void Add(double value, double maximum)
    {
        if (!double.IsFinite(value))
        {
            return;
        }

        _count++;
        _sum += value;
        _low = Math.Min(_low, value);
        _high = Math.Max(_high, Math.Max(value, double.IsFinite(maximum) ? maximum : value));
        if (_kept < _top.Length)
        {
            _top[_kept] = value;
            RISE(_kept++);
        }
        else if (value > _top[0])
        {
            _top[0] = value;
            SINK();
        }
    }

    /// <summary>Gets the summary of everything added.</summary>
    /// <returns>The summary; its numbers are NaN when nothing was added.</returns>
    public MetricSummary ToSummary()
        => _count == 0
            ? new MetricSummary(path, 0, double.NaN, double.NaN, double.NaN, double.NaN)
            : new MetricSummary(path, _count, _low, _sum / _count, PERCENTILE(), _high);

    private double PERCENTILE()
    {
        double[] sorted = _top[.._kept];
        Array.Sort(sorted);
        double position = (_count - 1) * Rank;
        long below = (long)position;
        int index = (int)(below - (_count - _kept));
        double low = sorted[Math.Clamp(index, 0, _kept - 1)];
        double high = sorted[Math.Clamp(index + 1, 0, _kept - 1)];
        return low + ((high - low) * (position - below));
    }

    private void RISE(int index)
    {
        while (index > 0)
        {
            int parent = (index - 1) / 2;
            if (_top[parent] <= _top[index])
            {
                return;
            }

            (_top[parent], _top[index]) = (_top[index], _top[parent]);
            index = parent;
        }
    }

    private void SINK()
    {
        int index = 0;
        while (true)
        {
            int child = (index * 2) + 1;
            if (child >= _kept)
            {
                return;
            }

            if (child + 1 < _kept && _top[child + 1] < _top[child])
            {
                child++;
            }

            if (_top[index] <= _top[child])
            {
                return;
            }

            (_top[index], _top[child]) = (_top[child], _top[index]);
            index = child;
        }
    }
}
