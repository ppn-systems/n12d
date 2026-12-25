// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Controls;

namespace Nalix.Dashboard.Pages.Shared;

/// <summary>
/// What a <see cref="MetricLanes"/> lane shows. A counter is drawn as its rate, with the total as a fact beside it.
/// </summary>
/// <param name="Label">The label.</param>
/// <param name="Path">The metric behind the headline number; the label leads to its page.</param>
/// <param name="Formatter">Formats the values; the metric's name decides when omitted.</param>
/// <param name="SecondName">The name of the second line.</param>
/// <param name="SecondPath">The metric of the second line, in the same unit.</param>
/// <param name="Facts">The facts beside the number, read on every render.</param>
/// <param name="Tone">The state of the lane, read on every render.</param>
/// <param name="IsSent">
/// Tells whether the server sends the metric although there was no number of it yet, so that the lane is there with a
/// dash; read on every render.
/// </param>
public sealed record LaneSpec(
    string Label,
    string Path,
    Func<double, string>? Formatter = null,
    string? SecondName = null,
    string? SecondPath = null,
    Func<IReadOnlyList<UiFact>>? Facts = null,
    Func<UiTone>? Tone = null,
    Func<bool>? IsSent = null);
