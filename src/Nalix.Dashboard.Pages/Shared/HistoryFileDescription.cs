// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using Microsoft.Extensions.Localization;
using Nalix.Dashboard.Application.History.Export;
using Nalix.Dashboard.Domain.History.Export;

namespace Nalix.Dashboard.Pages.Shared;

/// <summary>
/// Words an exported file in the current language.
/// </summary>
/// <param name="texts">The page texts.</param>
/// <param name="names">Names the metrics.</param>
public sealed class HistoryFileDescription(IStringLocalizer<Resources.Language> texts, MetricNames names)
{
    /// <summary>Describes a file.</summary>
    /// <param name="request">What it holds.</param>
    /// <param name="server">What the server is called on screen.</param>
    /// <param name="intervalMs">The recording interval of the server.</param>
    /// <returns>The description.</returns>
    public HistoryFileInfo Of(HistoryExportRequest request, string server, long intervalMs)
    {
        ArgumentNullException.ThrowIfNull(request);
        DateTimeOffset from = DateTimeOffset.FromUnixTimeMilliseconds(request.From).ToLocalTime();
        DateTimeOffset to = DateTimeOffset.FromUnixTimeMilliseconds(Math.Min(request.To, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())).ToLocalTime();
        bool samples = request.ReadsEverySample;
        string[] explanation =
        [
            texts["File_Source", server, MINUTE(from), MINUTE(to)],
            texts["File_Zone", from.ToString("zzz", CultureInfo.InvariantCulture)],
            texts[request.EverySample ? "File_Sample" : request.Minimum ? "File_BucketMinimum" : "File_Bucket",
                texts.Interval(request.EverySample ? intervalMs : request.StepMs), texts.Interval(intervalMs / 2)],
            texts[request.EverySample ? "File_GapSample" : "File_GapBucket"],
            texts["File_Digits"],
            texts[samples ? "Exp_SummaryOfSamples" : "Exp_SummaryOfAverages"],
        ];
        return new HistoryFileInfo(request, server, intervalMs, TimeZoneInfo.Local, [.. request.Metrics.Select(names.Full)], new HistoryFileTexts(
            texts["File_Data"], texts["Exp_Summary"], texts["File_Notes"], texts["File_Time"], texts["File_Metric"], texts["File_Path"], texts["File_Unit"],
            texts[samples ? "Met_Min" : "Exp_LowestAverage"], texts["Met_Average"], texts[samples ? "Exp_P95" : "Exp_P95OfAverages"], texts["Met_Max"],
            texts["His_Avg"], texts["Exp_Min"], texts["His_Max"], explanation));
    }

    private static string MINUTE(DateTimeOffset time) => time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
