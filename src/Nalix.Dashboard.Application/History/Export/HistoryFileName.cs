// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using System.Text;

namespace Nalix.Dashboard.Application.History.Export;

/// <summary>
/// Names exported files after the server, the period and the step.
/// </summary>
public static class HistoryFileName
{
    private const int MaxLabelLength = 40;

    /// <summary>Builds the name without its extension.</summary>
    /// <param name="info">What the file describes.</param>
    /// <returns>For example <c>nalix-game-01-20261216-20261222-5min</c>.</returns>
    public static string Of(HistoryFileInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        DateTimeOffset from = LOCAL(info.Request.From, info.Zone);
        DateTimeOffset to = LOCAL(info.Request.To, info.Zone);

        // Whole days are named by their dates; anything shorter needs the time as well.
        bool wholeDays = from.TimeOfDay == TimeSpan.Zero && LOCAL(info.Request.To + 1, info.Zone).TimeOfDay == TimeSpan.Zero;
        string format = wholeDays ? "yyyyMMdd" : "yyyyMMdd'T'HHmm";
        string start = from.ToString(format, CultureInfo.InvariantCulture);
        string end = to.ToString(format, CultureInfo.InvariantCulture);
        string step = STEP(info.Request.EverySample ? info.IntervalMs : info.Request.StepMs);
        return $"nalix-{Clean(info.Server)}-{(start == end ? start : start + "-" + end)}-{step}";
    }

    /// <summary>Keeps of a label what every file system accepts.</summary>
    /// <param name="label">The label.</param>
    /// <returns>Letters and digits, with single dashes for everything else.</returns>
    public static string Clean(string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        StringBuilder name = new(label.Length);
        foreach (char c in label)
        {
            if (char.IsLetterOrDigit(c) || c is '.' or '_')
            {
                _ = name.Append(c);
            }
            else if (name.Length > 0 && name[^1] != '-')
            {
                _ = name.Append('-');
            }
        }

        string cleaned = name.ToString(0, Math.Min(name.Length, MaxLabelLength)).Trim('-', '.', '_');
        return cleaned.Length == 0 ? "server" : cleaned;
    }

    private static DateTimeOffset LOCAL(long time, TimeZoneInfo zone) => TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(time), zone);

    private static string STEP(long ms) => ms switch
    {
        _ when ms % 3_600_000 == 0 => (ms / 3_600_000).ToString(CultureInfo.InvariantCulture) + "h",
        _ when ms % 60_000 == 0 => (ms / 60_000).ToString(CultureInfo.InvariantCulture) + "min",
        _ when ms % 1000 == 0 => (ms / 1000).ToString(CultureInfo.InvariantCulture) + "s",
        _ => ms.ToString(CultureInfo.InvariantCulture) + "ms",
    };
}
