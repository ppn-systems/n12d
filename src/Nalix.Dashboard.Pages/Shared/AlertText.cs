// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.Extensions.Localization;
using Nalix.Dashboard.Application.Alerts;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Controls;
using Nalix.Dashboard.Controls.Localization;
using Nalix.Dashboard.Domain.Diagnostics;

namespace Nalix.Dashboard.Pages.Shared;

/// <summary>
/// Puts an <see cref="Alert"/> into words and picks the page a click opens.
/// </summary>
public static class AlertText
{
    /// <summary>Writes the notification of an alert in the current language.</summary>
    /// <param name="alert">The alert.</param>
    /// <param name="localizer">The page texts.</param>
    /// <param name="fields">The names of report fields.</param>
    /// <returns>The notification. Findings and connection of a server each have one that is replaced, not stacked.</returns>
    public static NotificationText Of(Alert alert, IStringLocalizer localizer, FieldNames fields)
    {
        ArgumentNullException.ThrowIfNull(alert);
        ArgumentNullException.ThrowIfNull(localizer);
        ArgumentNullException.ThrowIfNull(fields);
        string server = alert.Server.Label;
        switch (alert)
        {
            case FindingsAlert { Findings: [DiagnosticFinding only] }:
                return new($"findings {alert.Server.Id}", localizer["Alert_Finding", NAME(only, fields)],
                    $"{localizer.Text(only.Message)}\n{server}", "metric?p=" + Uri.EscapeDataString(only.Metric), alert.Silent);

            case FindingsAlert { Findings: var findings }:
                return new($"findings {alert.Server.Id}", localizer["Hea_Criticals", findings.Count],
                    $"{string.Join(", ", findings.Select(f => NAME(f, fields)))}\n{server}", "diagnostics", alert.Silent);

            case ConnectionLostAlert { Lasted: var lasted }:
                return new($"connection {alert.Server.Id}", localizer["Alert_Lost"],
                    localizer["Alert_LostText", server, WHOLE(lasted)], "log", alert.Silent);

            case ConnectionRestoredAlert { Lasted: var lasted }:
                return new($"connection {alert.Server.Id}", localizer["Alert_Back"],
                    localizer["Alert_BackText", server, WHOLE(lasted)], "log", alert.Silent);

            default:
                throw new ArgumentOutOfRangeException(nameof(alert), alert, "No text for this alert.");
        }
    }

    private static string NAME(DiagnosticFinding finding, FieldNames fields) => fields.Of(finding.Metric[(finding.Metric.LastIndexOf('.') + 1)..]);

    // "30 s", not "30.0 s".
    private static string WHOLE(TimeSpan time) => time.TotalSeconds < 60 ? $"{(int)time.TotalSeconds} s" : UiFormat.Duration(time.TotalMilliseconds);
}
