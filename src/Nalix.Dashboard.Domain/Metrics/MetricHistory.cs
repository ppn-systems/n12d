// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// Keeps a <see cref="MetricSeries"/> for every numeric leaf seen in observation snapshots.
/// </summary>
/// <remarks>
/// Paths join property names with dots. Array items are addressed by their <c>Name</c>, <c>Type</c>,
/// <c>Id</c> or <c>Key</c> string when they have one (stable across samples), otherwise by index:
/// <c>Dispatch.MiddlewareMetrics[AuthMiddleware].TotalExecutions</c>.
/// </remarks>
public sealed class MetricHistory
{
    private const int MaxSeries = 4096;

    // A section counts as not measured once this many samples in a row lack it, plus the lateness of a busy browser.
    private const double MissedSamples = 3;
    private const double TimerSlackMs = 1000;

    private static readonly string[] s_itemKeys = ["Name", "Type", "Id", "Key"];

    private readonly Dictionary<string, MetricSeries> _series = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Parent, string Child), string> _paths = [];
    private readonly Dictionary<string, CounterRate> _counters = new(StringComparer.Ordinal);
    private readonly ProcessRates _rates = new();
    private double _gapMs;

    /// <summary>
    /// Initializes a new instance of the <see cref="MetricHistory"/> class.
    /// </summary>
    /// <param name="capacity">Samples kept per series.</param>
    public MetricHistory(int capacity) => Capacity = capacity;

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
    /// <returns>The series, or <see langword="null"/> when never seen.</returns>
    public MetricSeries? Get(string path) => _series.GetValueOrDefault(path);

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
    /// Records every numeric leaf of <paramref name="snapshot"/> plus the derived metrics.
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
            WALK(section, section.Name, t);
        }

        ADD(MetricPaths.RoundTripMs, t, snapshot.RoundTripMs);
        ADD(MetricPaths.PayloadBytes, t, snapshot.PayloadBytes);
        if (snapshot.Get(Sections.Process) is { } process)
        {
            _rates.Update(process, t, (path, value) => ADD(path, t, value));
        }
    }

    private void WALK(ReportNode node, string path, long t)
    {
        switch (node.Kind)
        {
            case ReportNodeKind.Number:
                ADD(path, t, node.Number);
                break;

            case ReportNodeKind.Object:
                foreach (ReportNode child in node.Children)
                {
                    WALK(child, JOIN(path, child.Name, '.'), t);
                }

                break;

            case ReportNodeKind.Array:
                foreach (ReportNode item in node.Children)
                {
                    WALK(item, JOIN(path, ITEM_KEY(item), '['), t);
                }

                break;

            default:
                break;
        }
    }

    private void ADD(string path, long t, double value)
    {
        if (!_series.TryGetValue(path, out MetricSeries? series))
        {
            if (_series.Count >= MaxSeries)
            {
                return;
            }

            series = new MetricSeries(path, Capacity);
            _series.Add(path, series);
        }

        series.Add(t, value, t - series.LatestTime > _gapMs);
    }

    private string JOIN(string parent, string child, char separator)
    {
        if (_paths.TryGetValue((parent, child), out string? path))
        {
            return path;
        }

        path = separator == '[' ? $"{parent}[{child}]" : $"{parent}.{child}";
        if (_paths.Count < MaxSeries * 4)
        {
            _paths[(parent, child)] = path;
        }

        return path;
    }

    private static string ITEM_KEY(ReportNode item)
    {
        if (item.Kind == ReportNodeKind.Object)
        {
            foreach (string key in s_itemKeys)
            {
                ReportNode? candidate = item.Get(key);
                if (candidate is { Kind: ReportNodeKind.String, Text.Length: > 0 })
                {
                    return candidate.Text;
                }
            }
        }

        return item.Name;
    }
}
