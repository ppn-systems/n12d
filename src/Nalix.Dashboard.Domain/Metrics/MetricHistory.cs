// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;
using Nalix.Observability.Contracts;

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

    private const int MaxLongLists = 256;

    // A section counts as not measured once this many samples in a row lack it, plus the lateness of a busy browser.
    private const double MissedSamples = 3;
    private const double TimerSlackMs = 1000;

    private readonly MetricSeriesSet _series;
    private readonly FollowedMetrics _followed;
    private readonly MetricPathCache _paths = new(MetricSeriesSet.MaxSeries * 2);
    private readonly HashSet<string> _longLists = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CounterRate> _counters = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CounterGrowth> _growths = new(StringComparer.Ordinal);
    private readonly ServerRestarts _restarts = new();
    private readonly SectionAnswers _answers = new();
    private readonly ProcessRates _rates;

    /// <summary>
    /// Initializes a new instance of the <see cref="MetricHistory"/> class.
    /// </summary>
    /// <param name="capacity">Samples kept per series.</param>
    /// <param name="previous">The history this one replaces; it goes on following the same metrics.</param>
    public MetricHistory(int capacity, MetricHistory? previous = null)
    {
        Capacity = capacity;
        _rates = new ProcessRates(_restarts);
        _followed = previous?._followed ?? new FollowedMetrics();
        _series = new MetricSeriesSet(capacity, _followed, path =>
        {
            _ = _counters.Remove(path);
            _ = _growths.Remove(path);
        });
    }

    /// <summary>Gets the samples kept per series.</summary>
    public int Capacity { get; }

    /// <summary>Gets the number of tracked series.</summary>
    public int Count => _series.All.Count;

    /// <summary>Gets the time of the most recent snapshot in Unix milliseconds, or 0 before the first.</summary>
    public long LatestTime => _series.Time;

    /// <summary>Gets all series keyed by path.</summary>
    public IReadOnlyDictionary<string, MetricSeries> Series => _series.All;

    /// <summary>
    /// Gets a series by path.
    /// </summary>
    /// <param name="path">The metric path.</param>
    /// <returns>The series, or <see langword="null"/> when never recorded.</returns>
    public MetricSeries? Get(string path) => _series.All.GetValueOrDefault(path);

    /// <summary>
    /// Gets the value of a metric as it is now. <see cref="MetricSeries.Latest"/> is the last number there was, which
    /// the server may not report any more.
    /// </summary>
    /// <param name="path">The metric path.</param>
    /// <returns>The value, or NaN when it is not known.</returns>
    public double Current(string path) => Get(path) is { } series && IsCurrent(series) ? series.Latest : double.NaN;

    /// <summary>Tells whether the latest value of a series is the one of now.</summary>
    /// <param name="series">A series of this history.</param>
    /// <returns><see langword="true"/> when it came with the latest answer for its section.</returns>
    public bool IsCurrent(MetricSeries series)
    {
        ArgumentNullException.ThrowIfNull(series);
        return _answers.IsCurrent(series);
    }

    /// <summary>
    /// Keeps the item a metric belongs to from now on, even if it is in a long list. The latest few are remembered.
    /// </summary>
    /// <param name="path">The metric path.</param>
    public void Follow(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        _followed.Open(path);
    }

    /// <summary>
    /// Keeps the items these metrics belong to for as long as they are named here, whatever else is followed.
    /// </summary>
    /// <param name="paths">The metric paths. They replace the ones of the previous call.</param>
    public void Require(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _followed.Require(paths);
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

            rate = new CounterRate(total, _answers, _restarts);
            _counters.Add(path, rate);
        }

        rate.Update(Get("Process.UptimeMs")?.Latest ?? double.NaN);
        return rate;
    }

    /// <summary>
    /// Gets how much a metric changed over its kept samples: the latest less the oldest, and for a counter what was
    /// counted, across restarts of the server.
    /// </summary>
    /// <param name="path">The metric path.</param>
    /// <returns>The change, or NaN when the metric was never seen.</returns>
    public double Change(string path)
    {
        if (Get(path) is not { Count: > 0 } series)
        {
            return double.NaN;
        }

        if (!Counters.Contains(path))
        {
            return series.Latest - series.Values[0];
        }

        if (!_growths.TryGetValue(path, out CounterGrowth? growth))
        {
            growth = new CounterGrowth(series, _restarts);
            _growths.Add(path, growth);
        }

        return growth.Update();
    }

    /// <summary>
    /// Records <paramref name="snapshot"/> plus the derived metrics.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="intervalMs">The time between samples, which tells a gap from a late sample; 0 when unknown.</param>
    /// <param name="asked">The sections asked for; when omitted, the ones found count as asked.</param>
    public void Record(ObservationSnapshot snapshot, double intervalMs = 0, RuntimeObservationTargets asked = RuntimeObservationTargets.NONE)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        // Samples never overlap, so a slow answer stretches the interval without anything having been left out.
        double gapMs = intervalMs > 0 ? (MissedSamples * Math.Max(intervalMs, snapshot.RoundTripMs)) + TimerSlackMs : double.PositiveInfinity;
        _series.Begin(snapshot.SampledAt, gapMs);
        _answers.Take(snapshot, asked);

        foreach (ReportNode section in snapshot.Root.Children)
        {
            WALK(section, section.Name, isItem: false);
        }

        _series.Add(MetricPaths.RoundTripMs, snapshot.RoundTripMs, isItem: false);
        _series.Add(MetricPaths.PayloadBytes, snapshot.PayloadBytes, isItem: false);
        if (snapshot.Get(Sections.Process) is { } process)
        {
            // Before the rates, which must not be worked out from two processes.
            if (process.TryGetNumber("UptimeMs", out double uptimeMs))
            {
                _restarts.Observe(snapshot.SampledAt, uptimeMs);
            }

            _rates.Update(process, snapshot.SampledAt, (path, value) => _series.Add(path, value, isItem: false));
        }
    }

    private void WALK(ReportNode node, string path, bool isItem)
    {
        switch (node.Kind)
        {
            case ReportNodeKind.Number:
                _series.Add(path, node.Number, isItem);
                break;

            case ReportNodeKind.Object:
                bool isLong = IS_LONG_GROUP(node);
                if (isLong)
                {
                    WALK_FOLLOWED(node, path, '.');
                }

                foreach (ReportNode child in node.Children)
                {
                    if (!isLong || !child.IsContainer)
                    {
                        WALK(child, _paths.Join(path, child.Name, '.'), isItem);
                    }
                }

                break;

            case ReportNodeKind.Array when node.Children.Count > LongList:
                WALK_FOLLOWED(node, path, '[');
                break;

            case ReportNodeKind.Array:
                foreach (ReportNode item in node.Children)
                {
                    WALK(item, _paths.Join(path, MetricPaths.ItemKey(item), '['), isItem: true);
                }

                break;

            default:
                break;
        }
    }

    // Finds the followed items by comparing keys, so no path is built for the hundreds nobody looks at.
    private void WALK_FOLLOWED(ReportNode list, string path, char separator)
    {
        if (_longLists.Count >= MaxLongLists)
        {
            _longLists.Clear();
        }

        _ = _longLists.Add(path);
        foreach (string followed in _followed.Paths)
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
                    WALK(item, _paths.Join(path, key, separator), isItem: true);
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
}
