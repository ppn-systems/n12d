// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Controls;

/// <summary>
/// A limit drawn as a dashed line across a chart.
/// </summary>
/// <param name="Value">The value.</param>
/// <param name="Tone">The colour of the line: a warning or danger.</param>
public readonly record struct UiChartLimit(double Value, UiTone Tone)
{
    // A limit further away than this many times the data would flatten the data, so it is named and not drawn.
    private const double MaxStretch = 10;

    /// <summary>Gets the CSS colour of the line.</summary>
    public string Color => Tone == UiTone.Danger ? "var(--danger)" : "var(--warning)";

    /// <summary>Widens a value range so that it covers this limit, unless that would flatten the data.</summary>
    /// <param name="min">The lowest value of the data.</param>
    /// <param name="max">The highest value of the data.</param>
    /// <returns>The range to fit the axis to.</returns>
    public (double Min, double Max) Extend(double min, double max)
        => Value > max && Value <= max * MaxStretch ? (min, Value)
        : Value < min && Value >= min * MaxStretch && min < 0 ? (Value, max)
        : (min, max);
}
