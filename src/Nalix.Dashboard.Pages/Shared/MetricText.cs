// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.Extensions.Localization;
using Nalix.Dashboard.Controls;
using Nalix.Dashboard.Controls.Localization;
using Nalix.Dashboard.Domain.Metrics;

namespace Nalix.Dashboard.Pages.Shared;

/// <summary>
/// Puts metrics and the rates of counters into words.
/// </summary>
public static class MetricText
{
    /// <summary>Names a metric where nothing around it tells which section it belongs to.</summary>
    /// <param name="localizer">The page texts.</param>
    /// <param name="fields">The field names, for metrics without a name of their own.</param>
    /// <param name="path">The metric path.</param>
    /// <returns>The name of its lane if it has one.</returns>
    public static string MetricName(this IStringLocalizer localizer, FieldNames fields, string path)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        ArgumentNullException.ThrowIfNull(fields);
        LocalizedString text = localizer["Metric_" + path];
        text = text.ResourceNotFound ? localizer["Lane_" + path] : text;
        return text.ResourceNotFound ? fields.Of(MetricPaths.FieldOf(path)) : text.Value;
    }

    /// <summary>Makes the formatter for a counter's rate.</summary>
    /// <param name="localizer">The page texts.</param>
    /// <param name="rate">The rate, which knows its pace.</param>
    /// <param name="field">The field name of the counter.</param>
    /// <returns>Formats the values of <see cref="ChartWindow.Slice(CounterRate, string, int, int)"/>.</returns>
    public static Func<double, string> RateText(this IStringLocalizer localizer, CounterRate rate, string field)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        ArgumentNullException.ThrowIfNull(rate);
        return rate.IsSlow
            ? value => localizer["Unit_PerMinute", UiFormat.Compact(value)]
            : UiFormat.IsBytes(field) ? static value => UiFormat.Bytes(value) + "/s"
            : MetricUnit.Of(field) == "ms" ? static value => UiFormat.Duration(value) + "/s"
            : UiFormat.Rate;
    }
}
