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
/// <param name="Note">A short fact beside the numbers.</param>
/// <param name="Tone">Warn and Danger mark the lane.</param>
/// <param name="Href">Where the label leads.</param>
public sealed record UiLane(
    string Label,
    IReadOnlyList<UiChartSeries> Series,
    Func<double, string> Formatter,
    bool Binary = false,
    string? Note = null,
    UiTone Tone = UiTone.Neutral,
    string? Href = null);
