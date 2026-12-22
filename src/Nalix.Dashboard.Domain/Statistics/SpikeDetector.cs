// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Domain.Statistics;

/// <summary>
/// Points out bursts: samples far above anything the samples before them reached.
/// </summary>
/// <remarks>
/// The baseline is made of ranks (median and ninetieth percentile), so a series that bursts every few seconds has
/// bursts for a baseline, which a mean and a deviation never describe. A burst says what happened, not that something
/// is wrong, hence every finding is <see cref="FindingSeverity.Info"/>.
/// </remarks>
/// <param name="minRise">The least distance from the usual value worth mentioning, in the unit of the metric.</param>
/// <param name="factor">How many times the usual reach a burst has to be.</param>
/// <param name="falls">Whether a fall to a fraction of the usual value is worth mentioning too.</param>
public sealed class SpikeDetector(double minRise = 5, double factor = 4, bool falls = false)
{
    /// <summary>The most findings reported per series; older ones are left out.</summary>
    public const int MaxFindings = 5;

    private const int Baseline = 120;
    private const int MinSamples = 12;
    private const double Reach = 0.9;

    /// <summary>
    /// Scans a series and appends one <see cref="FindingKind.Spike"/> finding for each group of bursts.
    /// </summary>
    /// <param name="metric">The metric path that the findings refer to.</param>
    /// <param name="times">Unix-millisecond timestamps, one per sample.</param>
    /// <param name="values">The sample values. NaN samples are skipped.</param>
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

        if (values.Length <= MinSamples)
        {
            return;
        }

        // Only samples that stand out from the series as a whole are held against the samples before them.
        double overall = SeriesMath.Median(values);
        double ceiling = Math.Max(overall + minRise, overall * factor / 2);
        double floor = falls ? Math.Min(overall - minRise, overall / factor * 2) : double.NegativeInfinity;

        int first = output.Count;
        Burst? open = null;
        for (int i = MinSamples; i < values.Length; i++)
        {
            double value = values[i];
            if (!(value >= ceiling || value <= floor))
            {
                continue;
            }

            ReadOnlySpan<double> before = values[Math.Max(0, i - Baseline)..i];
            bool up = MOSTLY_BEYOND(before, value / factor, below: true, Reach);
            if (!up && !(falls && MOSTLY_BEYOND(before, value * factor, below: false, 0.5)))
            {
                continue;
            }

            double usual = SeriesMath.Median(before);
            if (Math.Abs(value - usual) < minRise)
            {
                continue;
            }

            if (open is { } running && times[i] - running.Last <= Incident.FoldMs)
            {
                bool stronger = Math.Abs(value - usual) > Math.Abs(running.Value - running.Usual);
                open = stronger
                    ? running with { Last = times[i], At = times[i], Value = value, Usual = usual }
                    : running with { Last = times[i] };
                continue;
            }

            CLOSE(metric, open, output);
            open = new Burst(times[i], times[i], times[i], value, usual);
        }

        CLOSE(metric, open, output);
        if (output.Count - first > MaxFindings)
        {
            output.RemoveRange(first, output.Count - first - MaxFindings);
        }
    }

    // Whether at least the given share of the samples lies on one side of a limit. Reading backwards from a level that has
    // lasted for a while gives up at once, so a step costs no more than a burst.
    private static bool MOSTLY_BEYOND(ReadOnlySpan<double> samples, double limit, bool below, double share)
    {
        int allowed = (int)(samples.Length * (1 - share));
        for (int i = samples.Length - 1; i >= 0; i--)
        {
            if ((below ? samples[i] > limit : samples[i] < limit) && --allowed < 0)
            {
                return false;
            }
        }

        return true;
    }

    private static void CLOSE(string metric, Burst? burst, List<DiagnosticFinding> output)
    {
        if (burst is { } b)
        {
            Notice message = new(b.Value > b.Usual ? NoticeCode.Spike : NoticeCode.Fell, new Quantity(metric, b.Value), new Quantity(metric, b.Usual));
            output.Add(new DiagnosticFinding(FindingKind.Spike, FindingSeverity.Info, metric, message, b.Value, b.At) { Since = b.Start });
        }
    }

    private readonly record struct Burst(long Start, long Last, long At, double Value, double Usual);
}
