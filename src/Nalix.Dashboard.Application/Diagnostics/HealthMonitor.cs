// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics;
using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Metrics;

namespace Nalix.Dashboard.Application.Diagnostics;

/// <summary>
/// Keeps one current analysis of the samples for everyone who needs it: the overview, the diagnostics page and the alerts.
/// </summary>
/// <remarks>
/// It analyses on demand, so nothing is spent while nobody asks. The detectors walk every kept sample, which takes a while in
/// the WebAssembly interpreter; with a long history the analysis therefore runs less often, not with more load.
/// </remarks>
public sealed class HealthMonitor
{
    /// <summary>The least time between two analyses, in sample time.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    // An analysis may take one part in this many of the time.
    private const int CostShare = 50;

    private readonly DashboardStore _store;
    private readonly DiagnosticsAnalyzer _analyzer = new();
    private MetricHistory? _history;
    private IReadOnlyList<MetricRule>? _rules;
    private long _samples;
    private double _pauseMs;

    /// <summary>
    /// Initializes a new instance of the <see cref="HealthMonitor"/> class.
    /// </summary>
    /// <param name="store">Holds the samples and the user's limits.</param>
    public HealthMonitor(DashboardStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// <summary>Gets the findings of the latest analysis, worst first.</summary>
    public IReadOnlyList<DiagnosticFinding> Findings { get; private set; } = [];

    /// <summary>Gets the verdict of the latest analysis.</summary>
    public HealthVerdict Verdict { get; private set; }

    /// <summary>Gets the time of the latest sample that was analysed, in Unix milliseconds, or 0.</summary>
    public long AnalyzedAt { get; private set; }

    /// <summary>
    /// Analyses the samples unless the latest analysis still holds.
    /// </summary>
    /// <param name="force">Whether to analyse in any case.</param>
    /// <returns><see langword="true"/> when it was analysed again.</returns>
    public bool Refresh(bool force = false)
    {
        MetricHistory history = _store.History;
        IReadOnlyList<MetricRule> rules = _store.Settings.Rules;
        long sampledAt = _store.Latest?.SampledAt ?? 0;
        long samples = _store.SampleCount;

        // The first samples after connecting are few and quick to analyse, and the verdict is waited for.
        bool settling = Verdict.Level == HealthLevel.Unknown && samples != _samples;
        if (!force && !settling && ReferenceEquals(history, _history) && ReferenceEquals(rules, _rules)
            && Math.Abs(sampledAt - AnalyzedAt) < _pauseMs)
        {
            return false;
        }

        long started = Stopwatch.GetTimestamp();
        Findings = _analyzer.Analyze(history, rules);
        Verdict = HealthVerdict.From(Findings, samples, sampledAt);
        _pauseMs = Math.Max(Interval.TotalMilliseconds, Stopwatch.GetElapsedTime(started).TotalMilliseconds * CostShare);
        _history = history;
        _rules = rules;
        _samples = samples;
        AnalyzedAt = sampledAt;
        return true;
    }
}
