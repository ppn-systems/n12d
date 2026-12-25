// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Controls;

/// <summary>
/// One lane of <see cref="UiLanes"/>: a measurement with its own scale on the shared time axis.
/// </summary>
/// <param name="Label">What is measured.</param>
/// <param name="Series">One or two lines in the same unit; the first one is the headline number.</param>
/// <param name="Formatter">Formats the values.</param>
/// <param name="Binary">Whether the values are bytes, so that the scale ends on a power of two.</param>
/// <param name="Tone">Warn and Danger mark the lane.</param>
/// <param name="Href">Where the label leads.</param>
public sealed record UiLane(
    string Label,
    IReadOnlyList<UiChartSeries> Series,
    Func<double, string> Formatter,
    bool Binary = false,
    UiTone Tone = UiTone.Neutral,
    string? Href = null)
{
    /// <summary>
    /// Gets the headline number when the last value of the first series does not tell it; NaN reads as a dash.
    /// </summary>
    public double? Now { get; init; }

    /// <summary>Gets the short facts beside the numbers.</summary>
    public IReadOnlyList<UiFact> Facts { get; init; } = [];
}
