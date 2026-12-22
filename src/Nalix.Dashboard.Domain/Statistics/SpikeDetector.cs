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
/// <param name="reach">The share of the samples before a burst that must be far below it.</param>
/// <param name="repeated">What to say when there was more than one burst.</param>
public sealed class SpikeDetector(double minRise = 5, double factor = 4, bool falls = false, double reach = 0.9, NoticeCode repeated = NoticeCode.Spikes)
{
    private const int Baseline = 120;
    private const int MinSamples = 12;

    /// <summary>
    /// Scans a series and appends one <see cref="FindingKind.Spike"/> finding for all its bursts: how many, and the strongest.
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

        Burst? all = null;
        int previous = -1;
        for (int i = MinSamples; i < values.Length; i++)
        {
            double value = values[i];
            if (!(value >= ceiling || value <= floor))
            {
                continue;
            }

            ReadOnlySpan<double> before = values[Math.Max(0, i - Baseline)..i];
            bool up = MOSTLY_BEYOND(before, value / factor, below: true, reach);
            if (!up && !(falls && MOSTLY_BEYOND(before, value * factor, below: false, 0.5)))
            {
                continue;
            }

            double usual = SeriesMath.Median(before);
            if (Math.Abs(value - usual) < minRise)
            {
                continue;
            }

            Burst burst = all ?? new Burst(times[i], times[i], 0, value, usual);
            bool stronger = Math.Abs(value - usual) > Math.Abs(burst.Value - burst.Usual);
            all = burst with
            {
                Last = times[i],
                Count = burst.Count + (previous == i - 1 ? 0 : 1),
                Value = stronger ? value : burst.Value,
                Usual = stronger ? usual : burst.Usual,
            };
            previous = i;
        }

        if (all is { } found)
        {
            output.Add(CREATE_FINDING(metric, found));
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

    private DiagnosticFinding CREATE_FINDING(string metric, Burst burst)
    {
        Quantity value = new(metric, burst.Value);
        Quantity usual = new(metric, burst.Usual);
        Notice message = burst.Value < burst.Usual ? new Notice(NoticeCode.Fell, value, usual)
            : burst.Count > 1 ? new Notice(repeated, value, usual, burst.Count)
            : new Notice(NoticeCode.Spike, value, usual);
        return new DiagnosticFinding(FindingKind.Spike, FindingSeverity.Info, metric, message, burst.Value, burst.Last) { Since = burst.Start };
    }

    private readonly record struct Burst(long Start, long Last, int Count, double Value, double Usual);
}
