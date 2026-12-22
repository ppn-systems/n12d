// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using System.Text;
using Nalix.Dashboard.Application.History.Export;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.History.Export;
using Nalix.Dashboard.Domain.Metrics;

namespace Nalix.Dashboard.Infrastructure.Export;

/// <summary>
/// <see cref="IHistoryDocuments"/> for CSV, JSON and Excel.
/// </summary>
public sealed class HistoryDocuments : IHistoryDocuments
{
    /// <inheritdoc/>
    public IHistoryDocument Create(HistoryFileInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        return info.Request.Format switch
        {
            HistoryFileFormat.Excel => new ExcelHistoryDocument(info),
            HistoryFileFormat.Json => new JsonHistoryDocument(info),
            HistoryFileFormat.CsvLong => new CsvHistoryDocument(info, oneMetricPerRow: true),
            HistoryFileFormat.CsvWide or _ => new CsvHistoryDocument(info, oneMetricPerRow: false),
        };
    }

    /// <inheritdoc/>
    public byte[] Summarize(HistoryFileInfo info, IReadOnlyList<MetricSummary> summary)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(summary);
        HistoryFileTexts texts = info.Texts;
        StringBuilder csv = new("\uFEFF");
        LINE(csv, [texts.Metric, texts.Path, texts.Unit, texts.Minimum, texts.Average, texts.Percentile95, texts.Maximum]);
        for (int m = 0; m < summary.Count; m++)
        {
            MetricSummary metric = summary[m];
            string[] texted = [CsvCell.Of(info.Names[m]), CsvCell.Of(metric.Path), MetricUnit.Of(metric.Path)];
            double[] numbers = [metric.Minimum, metric.Average, metric.Percentile95, metric.Maximum];
            _ = csv.AppendJoin(',', texted.Concat(numbers.Select(static n => double.IsFinite(n) ? n.ToString("R", CultureInfo.InvariantCulture) : string.Empty))).Append('\n');
        }

        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    /// <summary>Names the number columns of a metric in files for programs.</summary>
    /// <param name="path">The metric path.</param>
    /// <param name="stat">What the number is.</param>
    /// <returns>For example <c>Process.CpuPercent avg</c>.</returns>
    internal static string Column(string path, HistoryStat stat) => stat switch
    {
        HistoryStat.Average => path + " avg",
        HistoryStat.Minimum => path + " min",
        HistoryStat.Maximum => path + " max",
        HistoryStat.Value or _ => path,
    };

    private static void LINE(StringBuilder csv, string[] cells) => csv.AppendJoin(',', cells.Select(CsvCell.Of)).Append('\n');
}
