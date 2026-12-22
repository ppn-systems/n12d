// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Domain.Statistics;

/// <summary>
/// Finds a steady climb that is still going on, such as a leak or a queue that is never drained.
/// </summary>
/// <remarks>
/// A managed heap rises between two collections and falls after one, so its values say little and its floor says
/// everything: the time is cut into equal slices, and the line is fitted through the lowest value of each.
/// </remarks>
/// <param name="minGrowth">The least growth that matters, in the unit of the metric.</param>
/// <param name="minRelativeGrowth">The least growth as a share of the level it started from.</param>
/// <param name="ampleGrowth">Growth that matters however large the starting level is.</param>
/// <param name="criticalGrowth">The growth from which a climb that at least doubled the level is critical.</param>
public sealed class TrendDetector(
    double minGrowth = 0,
    double minRelativeGrowth = 0.25,
    double ampleGrowth = double.PositiveInfinity,
    double criticalGrowth = double.PositiveInfinity)
{
    /// <summary>The shortest climb that is reported, in minutes.</summary>
    public const double MinMinutes = 3;

    // A climb is looked for in the last minutes first, so that a long calm before it does not hide it, and then over the
    // last hour, where a slow one shows. Over many hours a server simply follows its users.
    private const double ShortMinutes = 5;
    private const double LongMinutes = 60;

    private const int Slices = 12;
    private const int MinSlices = 6;
    private const double MinRSquared = 0.8;
    private const double MillisecondsPerMinute = 60_000;

    /// <summary>
    /// Looks at the end of a series and appends a <see cref="FindingKind.Trend"/> finding when it climbs steadily.
    /// </summary>
    /// <param name="metric">The metric path that the finding refers to.</param>
    /// <param name="times">Unix-millisecond timestamps, one per sample.</param>
    /// <param name="values">The sample values. NaN samples are skipped.</param>
    /// <param name="output">The list that receives the finding, if any.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="times"/> and <paramref name="values"/> differ in length.</exception>
    public void Detect(string metric, ReadOnlySpan<long> times, ReadOnlySpan<double> values, List<DiagnosticFinding> output)
    {
        ArgumentNullException.ThrowIfNull(metric);
        ArgumentNullException.ThrowIfNull(output);
        if (times.Length != values.Length)
        {
            throw new ArgumentException("times and values must have the same length.", nameof(values));
        }

        if (times.Length == 0)
        {
            return;
        }

        DiagnosticFinding? lately = LOOK(metric, times, values, ShortMinutes);
        DiagnosticFinding? overall = LOOK(metric, times, values, LongMinutes);
        if ((overall?.Severity > lately?.Severity ? overall : lately ?? overall) is { } finding)
        {
            output.Add(finding);
        }
    }

    private DiagnosticFinding? LOOK(string metric, ReadOnlySpan<long> times, ReadOnlySpan<double> values, double minutes)
    {
        long end = times[^1];
        long start = Math.Max(times[0], end - (long)(minutes * MillisecondsPerMinute));
        double length = (end - start) / MillisecondsPerMinute;
        if (length < MinMinutes)
        {
            return null;
        }

        Span<double> floors = stackalloc double[Slices];
        floors.Fill(double.PositiveInfinity);
        for (int i = times.Length - 1; i >= 0 && times[i] >= start; i--)
        {
            int slice = Math.Min(Slices - 1, (int)((times[i] - start) * Slices / (end - start)));
            floors[slice] = values[i] < floors[slice] ? values[i] : floors[slice];
        }

        Span<double> x = stackalloc double[Slices];
        Span<double> y = stackalloc double[Slices];
        int count = 0;
        for (int s = 0; s < Slices; s++)
        {
            if (double.IsFinite(floors[s]))
            {
                x[count] = (s + 0.5) * length / Slices;
                y[count++] = floors[s];
            }
        }

        if (count < MinSlices)
        {
            return null;
        }

        LinearFit fit = SeriesMath.Fit(x[..count], y[..count]);
        double growth = fit.Slope * length;
        double level = Math.Max(0, fit.Intercept);
        bool matters = growth >= minGrowth && (growth >= level * minRelativeGrowth || growth >= ampleGrowth);

        // The last quarter must have gone up too: a climb that has ended is no longer a trend.
        bool goesOn = y[count - 1] - y[count - 1 - (count / 4)] >= growth / Slices;
        if (!(growth > 0) || !matters || !goesOn || fit.RSquared < MinRSquared)
        {
            return null;
        }

        FindingSeverity severity = growth >= criticalGrowth && growth >= level ? FindingSeverity.Critical : FindingSeverity.Warning;
        Notice message = new(NoticeCode.Rising, new Quantity(metric, fit.Slope), length.ToString("0.#", CultureInfo.InvariantCulture));
        return new DiagnosticFinding(FindingKind.Trend, severity, metric, message, fit.Slope, end) { Since = start };
    }
}
