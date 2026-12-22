// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// Keeps a <see cref="MetricSeries"/> for the numeric leaves of observation snapshots.
/// </summary>
/// <remarks>
/// Paths join property names with dots. Array items are addressed by their <c>Name</c>, <c>Type</c>,
/// <c>Id</c> or <c>Key</c> string when they have one (stable across samples), otherwise by index:
/// <c>Dispatch.MiddlewareMetrics[AuthMiddleware].TotalExecutions</c>.
/// <para>
/// Every value outside a list is kept, and so are the items of lists up to <see cref="LongList"/> items. A longer list
/// (a server can have over a thousand object pools) is kept only for the items named by <see cref="Follow"/> or <see cref="Require"/>.
/// </para>
/// </remarks>
public sealed class MetricHistory
{
    /// <summary>The most items a list can have and still be kept in full.</summary>
    public const int LongList = 32;

    private const int MaxScalars = 4096;
    private const int MaxItemValues = 2048;
    private const int MaxFollowed = 16;

    // A section counts as not measured once this many samples in a row lack it, plus the lateness of a busy browser.
    private const double MissedSamples = 3;
    private const double TimerSlackMs = 1000;

    private readonly Dictionary<string, MetricSeries> _series = new(StringComparer.Ordinal);
    private readonly MetricPathCache _paths = new((MaxScalars + MaxItemValues) * 2);
    private readonly HashSet<string> _longLists = new(StringComparer.Ordinal);
    private readonly List<string> _followed = [];
    private string[] _required = [];
    private string[] _wanted = [];
    private readonly Dictionary<string, CounterRate> _counters = new(StringComparer.Ordinal);
    private readonly ProcessRates _rates = new();
    private int _itemValues;
    private long _previousAt;
    private long _scalarsEvictedAt;
    private long _itemsEvictedAt;
    private double _gapMs;

    /// <summary>
    /// Initializes a new instance of the <see cref="MetricHistory"/> class.
    /// </summary>
    /// <param name="capacity">Samples kept per series.</param>
    /// <param name="previous">The history this one replaces; it goes on following the same metrics.</param>
    public MetricHistory(int capacity, MetricHistory? previous = null)
    {
        Capacity = capacity;
        if (previous is not null)
        {
            _followed.AddRange(previous._followed);
            Require(previous._required);
        }
    }

    /// <summary>Gets the samples kept per series.</summary>
    public int Capacity { get; }

    /// <summary>Gets the number of tracked series.</summary>
    public int Count => _series.Count;

    /// <summary>Gets the time of the most recent snapshot in Unix milliseconds, or 0 before the first.</summary>
    public long LatestTime { get; private set; }

    /// <summary>Gets all series keyed by path.</summary>
    public IReadOnlyDictionary<string, MetricSeries> Series => _series;

    /// <summary>
    /// Gets a series by path.
    /// </summary>
    /// <param name="path">The metric path.</param>
    /// <returns>The series, or <see langword="null"/> when never recorded.</returns>
    public MetricSeries? Get(string path) => _series.GetValueOrDefault(path);

    /// <summary>
    /// Keeps the item a metric belongs to from now on, even if it is in a long list. The latest few are remembered.
    /// </summary>
    /// <param name="path">The metric path.</param>
    public void Follow(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        _ = _followed.Remove(path);
        if (_followed.Count >= MaxFollowed)
        {
            _followed.RemoveAt(0);
        }

        _followed.Add(path);
        _wanted = [.. _followed.Union(_required)];
    }

    /// <summary>
    /// Keeps the items these metrics belong to for as long as they are named here, whatever else is followed.
    /// </summary>
    /// <param name="paths">The metric paths. They replace the ones of the previous call.</param>
    public void Require(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _required = [.. paths];
        _wanted = [.. _followed.Union(_required)];
    }

    /// <summary>
    /// Tells whether a metric is part of a long list, and therefore has no values from before it was followed.
    /// </summary>
    /// <param name="path">The metric path.</param>
    /// <returns><see langword="true"/> when it is kept only on request.</returns>
    public bool IsOnRequest(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        foreach (string list in _longLists)
        {
            if (IS_INSIDE(path, list))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets how fast a counter grows. It is worked out from the kept totals when asked for, so a counter nobody looks at
    /// costs nothing.
    /// </summary>
    /// <param name="path">The metric path of the counter.</param>
    /// <returns>The rate, or <see langword="null"/> when the path is not a known counter or was never seen.</returns>
    public CounterRate? Rate(string path)
    {
        if (!_counters.TryGetValue(path, out CounterRate? rate))
        {
            if (!Counters.Contains(path) || Get(path) is not { } total)
            {
                return null;
            }

            rate = new CounterRate(total);
            _counters.Add(path, rate);
        }

        rate.Update(Get("Process.UptimeMs")?.Latest ?? double.NaN);
        return rate;
    }

    /// <summary>
    /// Records <paramref name="snapshot"/> plus the derived metrics.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="intervalMs">The time between samples, which tells a gap from a late sample; 0 when unknown.</param>
    public void Record(ObservationSnapshot snapshot, double intervalMs = 0)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        long t = snapshot.SampledAt;
        LatestTime = t;

        // Samples never overlap, so a slow answer stretches the interval without anything having been left out.
        _gapMs = intervalMs > 0 ? (MissedSamples * Math.Max(intervalMs, snapshot.RoundTripMs)) + TimerSlackMs : double.PositiveInfinity;

        foreach (ReportNode section in snapshot.Root.Children)
        {
            WALK(section, section.Name, t, isItem: false);
        }

        ADD(MetricPaths.RoundTripMs, t, snapshot.RoundTripMs, isItem: false);
        ADD(MetricPaths.PayloadBytes, t, snapshot.PayloadBytes, isItem: false);
        if (snapshot.Get(Sections.Process) is { } process)
        {
            _rates.Update(process, t, (path, value) => ADD(path, t, value, isItem: false));
        }

        _previousAt = t;
    }

    private void WALK(ReportNode node, string path, long t, bool isItem)
    {
        switch (node.Kind)
        {
            case ReportNodeKind.Number:
                ADD(path, t, node.Number, isItem);
                break;

            case ReportNodeKind.Object:
                bool isLong = IS_LONG_GROUP(node);
                if (isLong)
                {
                    WALK_FOLLOWED(node, path, '.', t);
                }

                foreach (ReportNode child in node.Children)
                {
                    if (!isLong || !child.IsContainer)
                    {
                        WALK(child, _paths.Join(path, child.Name, '.'), t, isItem);
                    }
                }

                break;

            case ReportNodeKind.Array when node.Children.Count > LongList:
                WALK_FOLLOWED(node, path, '[', t);
                break;

            case ReportNodeKind.Array:
                foreach (ReportNode item in node.Children)
                {
                    WALK(item, _paths.Join(path, MetricPaths.ItemKey(item), '['), t, isItem: true);
                }

                break;

            default:
                break;
        }
    }

    // Finds the followed items by comparing keys, so no path is built for the hundreds nobody looks at.
    private void WALK_FOLLOWED(ReportNode list, string path, char separator, long t)
    {
        if (_longLists.Count >= MaxFollowed * MaxFollowed)
        {
            _longLists.Clear();
        }

        _ = _longLists.Add(path);
        foreach (string followed in _wanted)
        {
            if (!IS_INSIDE(followed, path) || followed[path.Length] != separator)
            {
                continue;
            }

            ReadOnlySpan<char> rest = followed.AsSpan(path.Length + 1);
            foreach (ReportNode item in list.Children)
            {
                string key = separator == '[' ? MetricPaths.ItemKey(item) : item.Name;
                if (rest.StartsWith(key, StringComparison.Ordinal)
                    && (rest.Length == key.Length || rest[key.Length] == (separator == '[' ? ']' : '.')))
                {
                    WALK(item, _paths.Join(path, key, separator), t, isItem: true);
                    break;
                }
            }
        }
    }

    // "WorkersByGroup": { "cleanup": { … }, "net": { … }, … } is a list whose items are properties.
    private static bool IS_LONG_GROUP(ReportNode node)
    {
        if (node.Children.Count <= LongList)
        {
            return false;
        }

        int containers = 0;
        foreach (ReportNode child in node.Children)
        {
            containers += child.IsContainer ? 1 : 0;
        }

        return containers > LongList;
    }

    private static bool IS_INSIDE(string path, string list)
        => path.Length > list.Length && path[list.Length] is '.' or '[' && path.StartsWith(list, StringComparison.Ordinal);

    private void ADD(string path, long t, double value, bool isItem)
    {
        if (_series.TryGetValue(path, out MetricSeries? series))
        {
            // Two items with one key, or two followed metrics of one item: a sample has one value per path.
            if (series.LatestTime != t)
            {
                series.Add(t, value, t - series.LatestTime > _gapMs);
            }

            return;
        }

        if (!HAS_ROOM(isItem, t) && !_wanted.Contains(path))
        {
            return;
        }

        series = new MetricSeries(path, isItem, Capacity);
        _series.Add(path, series);
        _itemValues += isItem ? 1 : 0;
        series.Add(t, value);
    }

    // Values and items of lists have separate limits, so a list can never crowd out a section opened later. When one
    // is reached, what has not been reported for longest makes room; what the previous sample had may still follow in this one.
    private bool HAS_ROOM(bool isItem, long t)
    {
        int limit = isItem ? MaxItemValues : MaxScalars;
        int count = isItem ? _itemValues : _series.Count - _itemValues;
        if (count < limit)
        {
            return true;
        }

        ref long evictedAt = ref isItem ? ref _itemsEvictedAt : ref _scalarsEvictedAt;
        if (evictedAt == t)
        {
            return false;
        }

        evictedAt = t;
        List<MetricSeries> stale = [];
        foreach (MetricSeries series in _series.Values)
        {
            if (series.IsItem == isItem && series.LatestTime < _previousAt && !_wanted.Contains(series.Path))
            {
                stale.Add(series);
            }
        }

        stale.Sort(static (a, b) => a.LatestTime.CompareTo(b.LatestTime));
        int removed = Math.Min(stale.Count, limit / 4);
        for (int i = 0; i < removed; i++)
        {
            _ = _series.Remove(stale[i].Path);
            _ = _counters.Remove(stale[i].Path);
        }

        _itemValues -= isItem ? removed : 0;
        return removed > 0;
    }
}
