// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Domain.Statistics;

/// <summary>
/// Finds stretches in which a metric stays above a limit. Only lasting load is a problem: a peak is
/// <see cref="FindingSeverity.Info"/> however high it is.
/// </summary>
/// <param name="warning">The value from which lasting load is a warning, in the unit of the metric.</param>
/// <param name="critical">The value from which lasting load is critical.</param>
/// <param name="timesUsual">
/// How many times the usual value the load must be as well, for metrics whose normal level depends on the place it is
/// measured from; 0 when the limits alone decide.
/// </param>
/// <param name="mentionsPeaks">Whether a peak that did not last is worth an <see cref="FindingSeverity.Info"/> finding.</param>
/// <param name="warningMs">How long a value must stay above the warning limit, in milliseconds.</param>
/// <param name="criticalMs">How long a value must stay above the critical limit, in milliseconds.</param>
public sealed class LoadDetector(
    double warning,
    double critical,
    double timesUsual = 0,
    bool mentionsPeaks = true,
    long warningMs = LoadDetector.WarningMs,
    long criticalMs = LoadDetector.CriticalMs)
{
    /// <summary>How long a value must stay above the warning limit unless a watch says otherwise, in milliseconds.</summary>
    public const long WarningMs = 20_000;

    /// <summary>How long a value must stay above the critical limit unless a watch says otherwise, in milliseconds.</summary>
    public const long CriticalMs = 30_000;

    private const long BaselineMs = 300_000;

    /// <summary>
    /// Scans a series and appends one <see cref="FindingKind.Spike"/> finding for each incident.
    /// </summary>
    /// <param name="metric">The metric path that the findings refer to.</param>
    /// <param name="times">Unix-millisecond timestamps, one per sample.</param>
    /// <param name="values">The sample values.</param>
    /// <param name="output">The list that receives the findings.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="times"/> and <paramref name="values"/> differ in length.</exception>
    public void Detect(string metric, ReadOnlySpan<long> times, ReadOnlySpan<double> values, List<DiagnosticFinding> output)
    {
        ArgumentNullException.ThrowIfNull(metric);
        ArgumentNullException.ThrowIfNull(output);
        if (times.Length != values.Length)
        {
            throw new ArgumentException("times and values must have the same length.", nameof(values));
        }

        int start = -1;
        int last = -1;
        for (int i = 0; i < values.Length; i++)
        {
            if (!(values[i] >= warning))
            {
                continue;
            }

            if (start >= 0 && times[i] - times[last] > Incident.FoldMs)
            {
                JUDGE(metric, times, values, start, last, output);
                start = -1;
            }

            start = start < 0 ? i : start;
            last = i;
        }

        if (start >= 0)
        {
            JUDGE(metric, times, values, start, last, output);
        }
    }

    private void JUDGE(string metric, ReadOnlySpan<long> times, ReadOnlySpan<double> values, int start, int last, List<DiagnosticFinding> output)
    {
        int from = start;
        while (from > 0 && times[start] - times[from - 1] <= BaselineMs)
        {
            from--;
        }

        bool known = start - from >= LastingLoad.MinSamples;
        double usual = known ? SeriesMath.Median(values[from..start]) : double.NaN;
        double warnAt = warning;
        double criticalAt = critical;
        if (timesUsual > 0)
        {
            // Without a baseline nobody can tell a slow server from a long way to it, so only the higher limit counts.
            warnAt = known ? Math.Max(warning, usual * timesUsual) : critical;
            criticalAt = known ? Math.Max(critical, usual * timesUsual) : double.PositiveInfinity;
        }

        LastingLoad? severe = LastingLoad.Find(times, values, start, last, criticalAt, criticalMs);
        if ((severe ?? LastingLoad.Find(times, values, start, last, warnAt, warningMs)) is { } load)
        {
            FindingSeverity severity = severe is null ? FindingSeverity.Warning : FindingSeverity.Critical;
            Quantity value = new(metric, load.Mean);
            Quantity duration = new("DurationMs", load.DurationMs);
            Notice message = known
                ? new Notice(NoticeCode.StaysHigh, value, duration, new Quantity(metric, usual))
                : new Notice(NoticeCode.AlwaysHigh, value, duration);
            output.Add(new DiagnosticFinding(FindingKind.Spike, severity, metric, message, load.Mean, times[load.Last]) { Since = times[load.First] });
            return;
        }

        if (!mentionsPeaks || !known)
        {
            return;
        }

        int peak = start;
        for (int i = start; i <= last; i++)
        {
            peak = values[i] > values[peak] ? i : peak;
        }

        if (values[peak] >= warnAt)
        {
            Notice message = new(NoticeCode.Spike, new Quantity(metric, values[peak]), new Quantity(metric, usual));
            output.Add(new DiagnosticFinding(FindingKind.Spike, FindingSeverity.Info, metric, message, values[peak], times[peak]) { Since = times[start] });
        }
    }
}
