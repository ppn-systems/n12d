// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Metrics;

namespace Nalix.Dashboard.Controls;

/// <summary>
/// Maps <see cref="UiTone"/> and remarkable values to the CSS classes and colour tokens used by the controls.
/// </summary>
internal static class UiCss
{
    /// <summary>Returns the modifier class for a tone's status dot; empty for neutral.</summary>
    /// <param name="tone">The tone.</param>
    /// <returns>A CSS class name, or an empty string.</returns>
    public static string ToneClass(UiTone tone) => tone switch
    {
        UiTone.Accent => "ui-tone--accent",
        UiTone.Ok => "ui-tone--success",
        UiTone.Warn => "ui-tone--warning",
        UiTone.Danger => "ui-tone--danger",
        _ => string.Empty,
    };

    /// <summary>Returns the classes of a number that <see cref="Remarkable"/> marks, on a tile or in a table.</summary>
    /// <param name="field">The field name.</param>
    /// <param name="value">The value.</param>
    /// <returns>The classes, or <see langword="null"/> for a number like any other.</returns>
    public static string? RemarkClass(string field, double value) => Remarkable.Of(field, value) switch
    {
        Remark.Problem => "ui-notable is-problem",
        Remark.Notable => "ui-notable",
        _ => null,
    };

    /// <summary>Returns the badge modifier class for a tone.</summary>
    /// <param name="tone">The tone.</param>
    /// <returns>A CSS class name.</returns>
    public static string BadgeClass(UiTone tone) => tone switch
    {
        UiTone.Accent => "ui-badge--accent",
        UiTone.Ok => "ui-badge--success",
        UiTone.Warn => "ui-badge--warning",
        UiTone.Danger => "ui-badge--danger",
        _ => "ui-badge--neutral",
    };
}
