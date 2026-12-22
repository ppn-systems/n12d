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
public sealed class LoadDetector(double warning, double critical, double timesUsual = 0, bool mentionsPeaks = true)
{
    /// <summary>How long a value must stay above the warning limit, in milliseconds.</summary>
    public const long WarningMs = 20_000;

    /// <summary>How long a value must stay above the critical limit, in milliseconds.</summary>
    public const long CriticalMs = 30_000;

    // Lasting load may dip: four samples in five above the limit are enough. Slow sampling still needs this many.
    private const double LastingShare = 0.8;
    private const int MinSamples = 5;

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

        bool known = start - from >= MinSamples;
        double usual = known ? SeriesMath.Median(values[from..start]) : double.NaN;
        double warnAt = warning;
        double criticalAt = critical;
        if (timesUsual > 0)
        {
            // Without a baseline nobody can tell a slow server from a long way to it, so only the higher limit counts.
            warnAt = known ? Math.Max(warning, usual * timesUsual) : critical;
            criticalAt = known ? Math.Max(critical, usual * timesUsual) : double.PositiveInfinity;
        }

        Stretch severe = LASTING(times, values, start, last, criticalAt, CriticalMs);
        Stretch stretch = severe.Count > 0 ? severe : LASTING(times, values, start, last, warnAt, WarningMs);
        if (stretch.Count > 0)
        {
            FindingSeverity severity = severe.Count > 0 ? FindingSeverity.Critical : FindingSeverity.Warning;
            Quantity value = new(metric, stretch.Mean);
            Quantity duration = new("DurationMs", times[stretch.Last] - times[stretch.First]);
            Notice message = known
                ? new Notice(NoticeCode.StaysHigh, value, duration, new Quantity(metric, usual))
                : new Notice(NoticeCode.AlwaysHigh, value, duration);
            output.Add(new DiagnosticFinding(FindingKind.Spike, severity, metric, message, stretch.Mean, times[stretch.Last]) { Since = times[stretch.First] });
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

    // Slides a window of the given length over the incident; every place where most of it is above the limit belongs to
    // the lasting stretch.
    private static Stretch LASTING(ReadOnlySpan<long> times, ReadOnlySpan<double> values, int start, int last, double limit, long lengthMs)
    {
        Stretch stretch = default;
        int left = start;
        int above = 0;
        int counted = start;
        double sum = 0;
        for (int i = start; i <= last; i++)
        {
            above += values[i] >= limit ? 1 : 0;
            while (i - left >= MinSamples && times[i] - times[left + 1] >= lengthMs)
            {
                above -= values[left] >= limit ? 1 : 0;
                left++;
            }

            int size = i - left + 1;
            if (size < MinSamples || times[i] - times[left] < lengthMs || above < size * LastingShare || values[i] < limit)
            {
                continue;
            }

            if (stretch.Count == 0)
            {
                // It began where the values first went over the limit, which may be before the window.
                stretch.First = left;
                while (stretch.First > start && values[stretch.First - 1] >= limit)
                {
                    stretch.First--;
                }
            }

            for (counted = stretch.Count == 0 ? stretch.First : Math.Max(counted, left); counted <= i; counted++)
            {
                if (values[counted] >= limit)
                {
                    sum += values[counted];
                    stretch.Count++;
                }
            }

            stretch.Last = i;
        }

        // The average of a noisy stretch has no decimals worth reading, and half a queued item does not exist.
        double mean = stretch.Count > 0 ? sum / stretch.Count : 0;
        stretch.Mean = Math.Round(mean, mean < 10 ? 1 : 0);
        return stretch;
    }

    private struct Stretch
    {
        public int First;
        public int Last;
        public int Count;
        public double Mean;
    }
}
