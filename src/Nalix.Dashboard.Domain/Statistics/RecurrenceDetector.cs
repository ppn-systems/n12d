// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Domain.Statistics;

/// <summary>
/// Reads a counter of things that should not happen, such as errors. One that keeps counting up is a problem; the total
/// itself is history, and a single jump is <see cref="FindingSeverity.Info"/>.
/// </summary>
/// <param name="warning">How many occurrences make a warning, once they keep coming.</param>
/// <param name="criticalPerMinute">How many within one minute are critical, once they keep coming.</param>
public sealed class RecurrenceDetector(double warning, double criticalPerMinute)
{
    /// <summary>How long the occurrences must go on, in milliseconds, before they count as recurring.</summary>
    public const long LastingMs = 20_000;

    private const long MinuteMs = 60_000;

    // Occurrences "keep coming" when the counter was seen to rise this many times.
    private const int MinRises = 3;

    /// <summary>
    /// Scans a counter and appends one <see cref="FindingKind.Spike"/> finding for each incident.
    /// </summary>
    /// <param name="metric">The metric path that the findings refer to.</param>
    /// <param name="times">Unix-millisecond timestamps, one per sample.</param>
    /// <param name="totals">The totals. One that goes backwards means the server restarted.</param>
    /// <param name="output">The list that receives the findings.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="times"/> and <paramref name="totals"/> differ in length.</exception>
    public void Detect(string metric, ReadOnlySpan<long> times, ReadOnlySpan<double> totals, List<DiagnosticFinding> output)
    {
        ArgumentNullException.ThrowIfNull(metric);
        ArgumentNullException.ThrowIfNull(output);
        if (times.Length != totals.Length)
        {
            throw new ArgumentException("times and totals must have the same length.", nameof(totals));
        }

        List<Rise>? rises = null;
        for (int i = 1; i < totals.Length; i++)
        {
            double more = totals[i] - totals[i - 1];
            if (!(more > 0))
            {
                continue;
            }

            rises ??= [];
            if (rises.Count > 0 && times[i] - rises[^1].At > Incident.FoldMs)
            {
                JUDGE(metric, rises, output);
                rises.Clear();
            }

            rises.Add(new Rise(times[i], more));
        }

        if (rises is { Count: > 0 })
        {
            JUDGE(metric, rises, output);
        }
    }

    private void JUDGE(string metric, List<Rise> rises, List<DiagnosticFinding> output)
    {
        double count = 0;
        double minute = 0;
        int left = 0;
        FindingSeverity severity = FindingSeverity.Info;
        for (int i = 0; i < rises.Count; i++)
        {
            count += rises[i].Count;
            minute += rises[i].Count;
            while (rises[i].At - rises[left].At >= MinuteMs)
            {
                minute -= rises[left++].Count;
            }

            if (minute >= criticalPerMinute && IS_LASTING(rises, left, i))
            {
                severity = FindingSeverity.Critical;
            }
        }

        if (severity == FindingSeverity.Info && count >= warning && IS_LASTING(rises, 0, rises.Count - 1))
        {
            severity = FindingSeverity.Warning;
        }

        long since = rises[0].At;
        long at = rises[^1].At;
        Notice message = at > since
            ? new Notice(NoticeCode.Recurring, new Quantity(metric, count), new Quantity("DurationMs", at - since))
            : new Notice(NoticeCode.Occurred, new Quantity(metric, count));
        output.Add(new DiagnosticFinding(FindingKind.Spike, severity, metric, message, count, at) { Since = since });
    }

    private static bool IS_LASTING(List<Rise> rises, int first, int last)
        => last - first + 1 >= MinRises && rises[last].At - rises[first].At >= LastingMs;

    private readonly record struct Rise(long At, double Count);
}
