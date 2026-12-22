// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.Extensions.Localization;
using Nalix.Dashboard.Controls;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Pages.Shared;

/// <summary>
/// Puts a <see cref="Notice"/> into words.
/// </summary>
public static class NoticeText
{
    /// <summary>Gets the text of a notice in the current language.</summary>
    /// <param name="localizer">The page texts, with one <c>Notice_*</c> entry per <see cref="NoticeCode"/>.</param>
    /// <param name="notice">The notice.</param>
    /// <returns>The text.</returns>
    public static string Text(this IStringLocalizer localizer, Notice notice)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        ArgumentNullException.ThrowIfNull(notice);
        object[] args = [.. notice.Args.Select(arg => arg is Notice inner ? localizer.Text(inner) : arg is Quantity amount ? UiFormat.Auto(amount.Metric, amount.Value) : arg)];
        return localizer["Notice_" + notice.Code, args];
    }

    /// <summary>Writes how long a breach must last, in whole seconds or minutes.</summary>
    /// <param name="localizer">The page texts.</param>
    /// <param name="seconds">The seconds.</param>
    /// <returns>The text, for example <c>30 s</c> or <c>2 min</c>.</returns>
    public static string Hold(this IStringLocalizer localizer, int seconds)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        return seconds >= 60 && seconds % 60 == 0 ? localizer["Limit_Minutes", seconds / 60] : localizer["Limit_Seconds", seconds];
    }
}
