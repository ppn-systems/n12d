// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Domain.Alerts;

/// <summary>
/// Decides which findings are news: one incident per problem that lasts, however often the analysis finds it again.
/// </summary>
/// <remarks>
/// <para>
/// The analysis looks at the whole kept history each time, so it repeats old findings. A metric is a candidate when it has a
/// recent critical finding that is newer than anything known about it, and has been quiet for the cool-down. It is
/// news when the next analysis still sees the problem; a burst that is over by then is dropped.
/// </para>
/// <para>Sample times are the only clock, so a pass that comes late judges like one that comes in time.</para>
/// </remarks>
/// <param name="coolDown">How long a metric must be free of new critical findings before the next one is a new incident.</param>
/// <param name="recent">How old a finding may be.</param>
public sealed class IncidentTracker(TimeSpan coolDown, TimeSpan recent)
{
    // The time of the latest finding of each metric that was told or seen.
    private readonly Dictionary<string, long> _known = new(StringComparer.Ordinal);
    private Dictionary<string, DiagnosticFinding> _candidates = new(StringComparer.Ordinal);
    private long? _judgedUpTo;

    /// <summary>
    /// Takes note of the current findings.
    /// </summary>
    /// <param name="findings">The findings of one analysis, of any kind.</param>
    /// <param name="history">The samples that were analysed.</param>
    /// <param name="sampledAt">The time of the latest analysed sample.</param>
    /// <param name="isSeen">Whether the user is looking, so that nothing in it is news later.</param>
    /// <returns>The finding of each new incident. Nothing on the first call, which only learns what is old.</returns>
    public IReadOnlyList<DiagnosticFinding> Observe(
        IReadOnlyList<DiagnosticFinding> findings, MetricHistory history, long sampledAt, bool isSeen = false)
    {
        ArgumentNullException.ThrowIfNull(findings);
        ArgumentNullException.ThrowIfNull(history);
        if (sampledAt == _judgedUpTo && !isSeen)
        {
            // The same samples again are no second opinion.
            return [];
        }

        Dictionary<string, DiagnosticFinding> current = NEWEST(findings, sampledAt);
        bool learns = isSeen || _judgedUpTo is null;
        _judgedUpTo = sampledAt;
        if (learns)
        {
            _candidates.Clear();
            foreach (DiagnosticFinding finding in current.Values)
            {
                _known[finding.Metric] = finding.At;
            }

            return [];
        }

        List<DiagnosticFinding> incidents = [];
        Dictionary<string, DiagnosticFinding> candidates = new(StringComparer.Ordinal);
        foreach (DiagnosticFinding candidate in _candidates.Values)
        {
            _ = current.TryGetValue(candidate.Metric, out DiagnosticFinding? again);
            bool lasts = candidate.Kind == FindingKind.Spike
                ? SpikePersistence.IsOngoing(candidate, history)
                : again is { Kind: not FindingKind.Spike };
            if (lasts)
            {
                DiagnosticFinding incident = again ?? candidate;
                incidents.Add(incident);
                _known[incident.Metric] = incident.At;
                _ = current.Remove(incident.Metric);
            }
        }

        foreach (DiagnosticFinding finding in current.Values)
        {
            if (_known.TryGetValue(finding.Metric, out long last) && finding.At - last < coolDown.TotalMilliseconds)
            {
                _known[finding.Metric] = finding.At;
            }
            else
            {
                candidates.Add(finding.Metric, finding);
            }
        }

        _candidates = candidates;
        return incidents;
    }

    /// <summary>Forgets everything; the next call only learns what is old again.</summary>
    public void Reset()
    {
        _known.Clear();
        _candidates.Clear();
        _judgedUpTo = null;
    }

    // The latest finding of each metric that could be news.
    private Dictionary<string, DiagnosticFinding> NEWEST(IReadOnlyList<DiagnosticFinding> findings, long sampledAt)
    {
        Dictionary<string, DiagnosticFinding> newest = new(StringComparer.Ordinal);
        foreach (DiagnosticFinding finding in findings)
        {
            if (finding.Severity == FindingSeverity.Critical && !IS_OVER(finding) && !IS_OLD(finding, sampledAt)
                && (!newest.TryGetValue(finding.Metric, out DiagnosticFinding? other) || other.At < finding.At))
            {
                newest[finding.Metric] = finding;
            }
        }

        return newest;
    }

    private static bool IS_OVER(DiagnosticFinding finding) => finding.Message.Code is NoticeCode.WasAboveLimit or NoticeCode.WasBelowLimit;

    // A spike is one moment, judged by the first analysis that saw it. When its baseline has left the kept history it can
    // look worse than it did then, which is not news.
    private bool IS_OLD(DiagnosticFinding finding, long sampledAt)
        => sampledAt - finding.At > recent.TotalMilliseconds
            || (_known.TryGetValue(finding.Metric, out long last) && finding.At <= last)
            || (finding.Kind == FindingKind.Spike && finding.At <= _judgedUpTo);
}
