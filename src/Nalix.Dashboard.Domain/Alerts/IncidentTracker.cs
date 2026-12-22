// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Domain.Alerts;

/// <summary>
/// Decides which findings are news: one incident per problem, however often the analysis finds it again.
/// </summary>
/// <remarks>
/// <para>
/// The analysis already sees to it that a critical finding is about something that lasts or keeps coming back. It looks at the
/// whole kept history each time, so it also repeats what is over. A metric is news when it has a critical finding that was
/// seen since the last analysis, and it had none for the cool-down before.
/// </para>
/// <para>
/// <see cref="DiagnosticFinding.Since"/> cannot tell incidents apart here: it moves on once the start of a long one has left the
/// kept history. Sample times are the only clock, so a pass that comes late judges like one that comes in time.
/// </para>
/// </remarks>
/// <param name="coolDown">How long a metric must be free of critical findings before the next one is a new incident.</param>
public sealed class IncidentTracker(TimeSpan coolDown)
{
    // When each metric was last seen in a critical state.
    private readonly Dictionary<string, long> _known = new(StringComparer.Ordinal);
    private long? _judgedUpTo;

    /// <summary>
    /// Takes note of the current findings.
    /// </summary>
    /// <param name="findings">The findings of one analysis, of any kind.</param>
    /// <param name="sampledAt">The time of the latest analysed sample.</param>
    /// <param name="isSeen">Whether the user is looking, so that nothing in it is news later.</param>
    /// <returns>The finding of each new incident. Nothing on the first call, which only learns what is old.</returns>
    public IReadOnlyList<DiagnosticFinding> Observe(IReadOnlyList<DiagnosticFinding> findings, long sampledAt, bool isSeen = false)
    {
        ArgumentNullException.ThrowIfNull(findings);
        bool learns = isSeen || _judgedUpTo is null;
        List<DiagnosticFinding> incidents = [];
        foreach (DiagnosticFinding finding in findings)
        {
            if (finding.Severity != FindingSeverity.Critical || IS_OVER(finding) || finding.At <= _judgedUpTo)
            {
                continue;
            }

            bool known = _known.TryGetValue(finding.Metric, out long last);
            _known[finding.Metric] = Math.Max(last, finding.At);
            if (!learns && (!known || finding.At - last >= coolDown.TotalMilliseconds))
            {
                incidents.Add(finding);
            }
        }

        _judgedUpTo = sampledAt;
        return incidents;
    }

    /// <summary>Forgets everything; the next call only learns what is old again.</summary>
    public void Reset()
    {
        _known.Clear();
        _judgedUpTo = null;
    }

    // A breached limit is still reported for a while after it ended.
    private static bool IS_OVER(DiagnosticFinding finding) => finding.Message.Code is NoticeCode.WasAboveLimit or NoticeCode.WasBelowLimit;
}
