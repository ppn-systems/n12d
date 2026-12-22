// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.Extensions.Localization;
using Nalix.Dashboard.Controls;

namespace Nalix.Dashboard.Pages.Shared;

/// <summary>
/// Writes a bucket length or a waiting time, which is mostly a whole number of one unit, in the current language.
/// </summary>
public static class IntervalText
{
    /// <summary>Formats an interval.</summary>
    /// <param name="texts">The page texts.</param>
    /// <param name="milliseconds">The length.</param>
    /// <returns>For example <c>10 s</c>, <c>5 min</c>, <c>1 h</c>; anything uneven as <see cref="UiFormat.Duration"/> writes it.</returns>
    public static string Interval(this IStringLocalizer texts, long milliseconds)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return milliseconds <= 0 ? UiFormat.Duration(milliseconds)
            : milliseconds % 86_400_000 == 0 ? texts["Unit_Days", milliseconds / 86_400_000]
            : milliseconds % 3_600_000 == 0 ? texts["Unit_Hours", milliseconds / 3_600_000]
            : milliseconds % 60_000 == 0 ? texts["Unit_Minutes", milliseconds / 60_000]
            : milliseconds % 1000 == 0 ? texts["Unit_Seconds", milliseconds / 1000]
            : UiFormat.Duration(milliseconds);
    }

    /// <summary>Formats a rough time in whole seconds, or whole minutes from one minute on.</summary>
    /// <param name="texts">The page texts.</param>
    /// <param name="time">The time.</param>
    /// <returns>For example <c>28 s</c> or <c>3 min</c>.</returns>
    public static string About(this IStringLocalizer texts, TimeSpan time) => time.TotalMinutes < 1
        ? texts.Interval(Math.Max(1, (long)Math.Ceiling(time.TotalSeconds)) * 1000)
        : texts.Interval((long)Math.Round(time.TotalMinutes) * 60_000);
}
