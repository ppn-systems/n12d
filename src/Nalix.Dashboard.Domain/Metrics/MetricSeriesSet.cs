// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// The kept series, limited in number.
/// </summary>
/// <param name="capacity">Samples kept per series.</param>
/// <param name="followed">The metrics that are never dropped to make room.</param>
/// <param name="onDropped">Receives the path of a series that made room for another.</param>
internal sealed class MetricSeriesSet(int capacity, FollowedMetrics followed, Action<string> onDropped)
{
    /// <summary>The most series kept.</summary>
    public const int MaxSeries = MaxScalars + MaxItemValues;

    private const int MaxScalars = 4096;
    private const int MaxItemValues = 2048;

    private readonly Dictionary<string, MetricSeries> _series = new(StringComparer.Ordinal);
    private int _itemValues;
    private double _gapMs;
    private long _previousTime;
    private long _scalarsEvictedAt;
    private long _itemsEvictedAt;

    /// <summary>Gets all series keyed by path.</summary>
    public IReadOnlyDictionary<string, MetricSeries> All => _series;

    /// <summary>Gets the time of the sample being added, Unix milliseconds, or 0 before the first.</summary>
    public long Time { get; private set; }

    /// <summary>Starts a sample; the values added next belong to it.</summary>
    /// <param name="time">Its time, Unix milliseconds.</param>
    /// <param name="gapMs">How long a series may lack values before that is a gap.</param>
    public void Begin(long time, double gapMs)
    {
        _previousTime = Time;
        Time = time;
        _gapMs = gapMs;
    }

    /// <summary>Adds a value of the current sample, unless there is no room for a new series.</summary>
    /// <param name="path">The metric path.</param>
    /// <param name="value">The value.</param>
    /// <param name="isItem">Whether the metric belongs to an item of a list.</param>
    public void Add(string path, double value, bool isItem)
    {
        if (_series.TryGetValue(path, out MetricSeries? series))
        {
            // Two items with one key, or two followed metrics of one item: a sample has one value per path.
            if (series.LatestTime != Time)
            {
                series.Add(Time, value, Time - series.LatestTime > _gapMs);
            }

            return;
        }

        if (!HAS_ROOM(isItem) && !followed.Contains(path))
        {
            return;
        }

        series = new MetricSeries(path, isItem, capacity);
        _series.Add(path, series);
        _itemValues += isItem ? 1 : 0;
        series.Add(Time, value);
    }

    // Values and items of lists have separate limits, so a list can never crowd out a section opened later. When one
    // is reached, what has not been reported for longest makes room; what the previous sample had may still follow in this one.
    private bool HAS_ROOM(bool isItem)
    {
        int limit = isItem ? MaxItemValues : MaxScalars;
        int count = isItem ? _itemValues : _series.Count - _itemValues;
        if (count < limit)
        {
            return true;
        }

        ref long evictedAt = ref isItem ? ref _itemsEvictedAt : ref _scalarsEvictedAt;
        if (evictedAt == Time)
        {
            return false;
        }

        evictedAt = Time;
        List<MetricSeries> stale = [];
        foreach (MetricSeries series in _series.Values)
        {
            if (series.IsItem == isItem && series.LatestTime < _previousTime && !followed.Contains(series.Path))
            {
                stale.Add(series);
            }
        }

        stale.Sort(static (a, b) => a.LatestTime.CompareTo(b.LatestTime));
        int removed = Math.Min(stale.Count, limit / 4);
        for (int i = 0; i < removed; i++)
        {
            _ = _series.Remove(stale[i].Path);
            onDropped(stale[i].Path);
        }

        _itemValues -= isItem ? removed : 0;
        return removed > 0;
    }
}
