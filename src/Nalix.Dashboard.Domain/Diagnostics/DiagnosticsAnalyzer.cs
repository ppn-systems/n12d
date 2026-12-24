// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Buffers;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Statistics;

namespace Nalix.Dashboard.Domain.Diagnostics;

/// <summary>
/// Runs the detectors over the metrics where they mean something; <see cref="MetricWatch"/> holds what is a problem in each, and <see cref="MetricRule"/> what the user added.
/// </summary>
/// <remarks>
/// A finding is a warning only when a value is high in absolute terms and stays there, or when something keeps going
/// wrong. How unusual a value is never decides by itself, because a calm server is full of unusual moments.
/// </remarks>
public sealed class DiagnosticsAnalyzer
{
    /// <summary>For how long after its start a server is warming up, in milliseconds: memory climbs then.</summary>
    public const double WarmUpMs = 300_000;

    // For metrics without a watch, asked for one at a time: nobody knows what they mean, so nothing in them is an alarm.
    private static readonly SpikeDetector s_anySpike = new();
    private static readonly TrendDetector s_anyTrend = new(minGrowth: 5);

    private readonly LimitDetector _limits = new();

    /// <summary>Gets the paths of the watched metrics.</summary>
    public static IReadOnlyList<string> Metrics { get; } = [.. MetricWatch.All.Select(static w => w.Metric).Distinct()];

    /// <summary>
    /// Analyses <paramref name="history"/>.
    /// </summary>
    /// <param name="history">The metric history.</param>
    /// <param name="rules">The user's limits.</param>
    /// <returns>Findings ordered by severity, then most recent first; at most one per metric and incident.</returns>
    public List<DiagnosticFinding> Analyze(MetricHistory history, IReadOnlyList<MetricRule> rules)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(rules);
        List<DiagnosticFinding> findings = [];
        foreach (MetricWatch watch in MetricWatch.All)
        {
            RUN(history, watch, findings);
        }

        foreach (MetricRule rule in rules)
        {
            _limits.Detect(rule, history, findings);
        }

        return SORT(findings);
    }

    /// <summary>
    /// Analyses one metric, whether it is watched or not.
    /// </summary>
    /// <param name="history">The metric history.</param>
    /// <param name="metric">The metric path.</param>
    /// <param name="rules">The user's limits; those of other metrics are passed over.</param>
    /// <returns>Findings ordered by severity, then most recent first.</returns>
    public List<DiagnosticFinding> Analyze(MetricHistory history, string metric, IReadOnlyList<MetricRule> rules)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(metric);
        ArgumentNullException.ThrowIfNull(rules);
        List<DiagnosticFinding> findings = [];
        bool watched = false;
        foreach (MetricWatch watch in MetricWatch.All)
        {
            if (string.Equals(watch.Metric, metric, StringComparison.Ordinal))
            {
                watched = true;
                RUN(history, watch, findings);
            }
        }

        // A counter always climbs, and its bursts are those of its rate. A clock climbs by itself.
        if (!watched && !Counters.Contains(metric) && !Clocks.Contains(metric) && history.Get(metric) is { } series)
        {
            SCAN(series, s_anySpike.Detect, findings);
            SCAN(series, s_anyTrend.Detect, findings);
            CALM_DOWN(findings, 0);
        }

        foreach (MetricRule rule in rules)
        {
            if (string.Equals(rule.Metric, metric, StringComparison.Ordinal))
            {
                _limits.Detect(rule, history, findings);
            }
        }

        return SORT(findings);
    }

    private static void RUN(MetricHistory history, MetricWatch watch, List<DiagnosticFinding> findings)
    {
        if (history.Get(watch.Metric) is not { } series)
        {
            return;
        }

        int before = findings.Count;
        SCAN(series, watch.Detect, findings);
        if (watch.IsWarmUp && findings.Count > before && history.Get("Process.UptimeMs") is { Count: > 0 } uptime
            && uptime.Latest - (uptime.LatestTime - findings[before].Since) < WarmUpMs)
        {
            CALM_DOWN(findings, before);
        }
    }

    private static void SCAN(MetricSeries series, Detect detect, List<DiagnosticFinding> findings)
    {
        int count = series.Count;
        long[] times = ArrayPool<long>.Shared.Rent(count);
        double[] values = ArrayPool<double>.Shared.Rent(count);
        try
        {
            series.CopyTo(times, values);
            if (Counters.Contains(series.Path))
            {
                SKIP_GAPS(series, values);
            }

            detect(series.Path, times.AsSpan(0, count), values.AsSpan(0, count), findings);
        }
        finally
        {
            ArrayPool<long>.Shared.Return(times);
            ArrayPool<double>.Shared.Return(values);
        }
    }

    // Nobody knows when a counter gained what it gained while nothing was measured, for example while the computer slept.
    // Read as one jump it would look like many errors within a second, so it is taken out.
    private static void SKIP_GAPS(MetricSeries series, double[] values)
    {
        int[] breaks = series.BreaksSince(series.Times[0]);
        double unseen = 0;
        for (int b = 0; b < breaks.Length; b++)
        {
            int end = b + 1 < breaks.Length ? breaks[b + 1] : series.Count;
            unseen += Math.Max(0, series.Values[breaks[b]] - series.Values[breaks[b] - 1]);
            for (int i = breaks[b]; i < end; i++)
            {
                values[i] -= unseen;
            }
        }
    }

    private static void CALM_DOWN(List<DiagnosticFinding> findings, int from)
    {
        for (int i = from; i < findings.Count; i++)
        {
            findings[i] = findings[i] with { Severity = FindingSeverity.Info };
        }
    }

    // A backlog may be found twice, as a level and as a climb: the graver finding speaks for both. The limits a user set
    // always speak, and for the rest where that would say nothing graver.
    private static List<DiagnosticFinding> SORT(List<DiagnosticFinding> findings)
    {
        findings.Sort(static (a, b) =>
        {
            int bySeverity = b.Severity.CompareTo(a.Severity);
            int byKind = (b.Kind == FindingKind.Limit).CompareTo(a.Kind == FindingKind.Limit);
            return bySeverity != 0 ? bySeverity : a.Metric == b.Metric && byKind != 0 ? byKind : b.At.CompareTo(a.At);
        });

        for (int i = findings.Count - 1; i > 0; i--)
        {
            DiagnosticFinding later = findings[i];
            if (later.Kind != FindingKind.Limit && findings.FindIndex(0, i, f => SPEAKS_FOR(f, later)) >= 0)
            {
                findings.RemoveAt(i);
            }
        }

        return findings;
    }

    // An incident that is over never hides one that still goes on.
    private static bool SPEAKS_FOR(DiagnosticFinding finding, DiagnosticFinding other)
        => finding.Metric == other.Metric && !finding.HasEnded
        && finding.Since <= other.At && other.At <= finding.At + Incident.FoldMs;
}
