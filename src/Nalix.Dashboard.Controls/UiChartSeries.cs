// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Controls;

/// <summary>
/// One line of a chart. <paramref name="Times"/> and <paramref name="Values"/> are parallel:
/// Unix milliseconds, ascending, and values; non-finite values are skipped.
/// </summary>
/// <param name="Name">The legend label.</param>
/// <param name="Times">The sample times, in Unix milliseconds.</param>
/// <param name="Values">The sample values.</param>
/// <param name="Tone">The line colour, used when <paramref name="Slot"/> is null.</param>
/// <param name="Slot">An optional palette slot (1 to 7, clamped). When set, the line uses <c>--chart-{Slot}</c>.</param>
public sealed record UiChartSeries(string Name, ReadOnlyMemory<long> Times, ReadOnlyMemory<double> Values, UiTone Tone, int? Slot = null)
{
    /// <summary>
    /// Gets the index of each sample that follows a gap, ascending. The line stops at a gap, and there is nothing to read in it.
    /// </summary>
    public ReadOnlyMemory<int> Breaks { get; init; }

    /// <summary>
    /// Gets a value indicating whether <see cref="Latest"/> is the value of now. It is for a chart of a chosen period.
    /// </summary>
    public bool IsCurrent { get; init; } = true;

    /// <summary>Gets the CSS colour of the line.</summary>
    public string Color => Slot is { } slot
        ? "var(--chart-" + Math.Clamp(slot, 1, 7).ToString(System.Globalization.CultureInfo.InvariantCulture) + ")"
        : Tone switch
        {
            UiTone.Accent => "var(--chart-1)",
            UiTone.Ok => "var(--chart-3)",
            UiTone.Warn => "var(--chart-4)",
            UiTone.Danger => "var(--danger)",
            _ => "var(--chart-muted)",
        };

    /// <summary>Gets the last finite value, or NaN.</summary>
    public double Latest
    {
        get
        {
            ReadOnlySpan<double> values = Values.Span;
            for (int i = values.Length - 1; i >= 0; i--)
            {
                if (double.IsFinite(values[i]))
                {
                    return values[i];
                }
            }

            return double.NaN;
        }
    }

    /// <summary>Gets the number to show while nothing is pointed at: <see cref="Latest"/> if it is current, or NaN.</summary>
    public double Current => IsCurrent ? Latest : double.NaN;

    /// <summary>Reads the sample closest to a time.</summary>
    /// <param name="time">The time, Unix milliseconds.</param>
    /// <returns>The value, or NaN when there is none or the time lies in a gap.</returns>
    public double At(long time)
    {
        ReadOnlySpan<long> times = Times.Span[..Math.Min(Times.Length, Values.Length)];
        if (times.IsEmpty)
        {
            return double.NaN;
        }

        int index = times.BinarySearch(time);
        if (index < 0)
        {
            index = Math.Min(~index, times.Length - 1);
            if (!Breaks.IsEmpty && time < times[index] && Breaks.Span.BinarySearch(index) >= 0)
            {
                return double.NaN;
            }

            if (index > 0 && time - times[index - 1] <= times[index] - time)
            {
                index--;
            }
        }

        return Values.Span[index];
    }

    /// <summary>Widens a value range so that it covers this series.</summary>
    /// <param name="min">The lowest value so far.</param>
    /// <param name="max">The highest value so far.</param>
    public void Extend(ref double min, ref double max)
    {
        foreach (double value in Values.Span)
        {
            if (double.IsFinite(value))
            {
                min = value < min ? value : min;
                max = value > max ? value : max;
            }
        }
    }
}
