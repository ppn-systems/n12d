// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Diagnostics;

/// <summary>
/// Decides which findings are news: one incident per problem, however often the analysis finds it again.
/// </summary>
/// <remarks>
/// The analysis looks at the whole kept history each time, so it repeats old findings. A metric is news when it has a
/// critical finding that is newer than anything known about it and the metric has been quiet for the cool-down.
/// Finding times are the only clock, so a pass that comes late judges like one that comes in time.
/// </remarks>
/// <param name="coolDown">How long a metric must be free of new critical findings before the next one is a new incident.</param>
public sealed class IncidentTracker(TimeSpan coolDown)
{
    private readonly Dictionary<string, long> _known = new(StringComparer.Ordinal);
    private long? _judgedUpTo;

    /// <summary>
    /// Takes note of the current findings.
    /// </summary>
    /// <param name="findings">The findings of one analysis, of any kind.</param>
    /// <param name="sampledAt">The time of the latest analysed sample.</param>
    /// <returns>The finding of each new incident, in the order given. Nothing on the first call, which only learns what is old.</returns>
    public IReadOnlyList<DiagnosticFinding> Observe(IReadOnlyList<DiagnosticFinding> findings, long sampledAt)
    {
        ArgumentNullException.ThrowIfNull(findings);
        Dictionary<string, DiagnosticFinding>? newest = null;
        foreach (DiagnosticFinding finding in findings)
        {
            if (finding.Severity == FindingSeverity.Critical && !IS_OLD(finding)
                && (newest is null || !newest.TryGetValue(finding.Metric, out DiagnosticFinding? other) || other.At < finding.At))
            {
                (newest ??= new(StringComparer.Ordinal))[finding.Metric] = finding;
            }
        }

        bool first = _judgedUpTo is null;
        _judgedUpTo = sampledAt;
        if (newest is null)
        {
            return [];
        }

        List<DiagnosticFinding> incidents = [];
        foreach (DiagnosticFinding finding in newest.Values)
        {
            bool quiet = !_known.TryGetValue(finding.Metric, out long last) || finding.At - last >= coolDown.TotalMilliseconds;
            _known[finding.Metric] = finding.At;
            if (quiet && !first)
            {
                incidents.Add(finding);
            }
        }

        return incidents;
    }

    /// <summary>Forgets everything; the next call only learns what is old again.</summary>
    public void Reset()
    {
        _known.Clear();
        _judgedUpTo = null;
    }

    // A spike is one moment, judged by the first analysis that saw it. When its baseline has left the kept history it can
    // look worse than it did then, which is not news.
    private bool IS_OLD(DiagnosticFinding finding)
        => (_known.TryGetValue(finding.Metric, out long last) && finding.At <= last)
            || (finding.Kind == FindingKind.Spike && finding.At <= _judgedUpTo);
}
