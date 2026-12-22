// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.History.Export;

/// <summary>
/// What to export.
/// </summary>
/// <param name="Metrics">The metric paths, in column order.</param>
/// <param name="From">The start, Unix milliseconds.</param>
/// <param name="To">The last millisecond, Unix milliseconds.</param>
/// <param name="StepMs">The bucket width, or 0 for every sample.</param>
/// <param name="Minimum">
/// Whether buckets also carry their minimum. The server answers with averages and maxima only, so this reads every sample.
/// </param>
/// <param name="Format">The file format.</param>
public sealed record HistoryExportRequest(IReadOnlyList<string> Metrics, long From, long To, long StepMs, bool Minimum, HistoryFileFormat Format)
{
    /// <summary>The most rows a spreadsheet opens, with the header.</summary>
    public const int SpreadsheetRows = 1_048_576;

    private static readonly HistoryStat[] s_value = [HistoryStat.Value];
    private static readonly HistoryStat[] s_buckets = [HistoryStat.Average, HistoryStat.Maximum];
    private static readonly HistoryStat[] s_all = [HistoryStat.Average, HistoryStat.Minimum, HistoryStat.Maximum];

    /// <summary>Gets a value indicating whether each recorded sample becomes a row.</summary>
    public bool EverySample => StepMs <= 0;

    /// <summary>Gets a value indicating whether every sample has to be read, whatever the rows are.</summary>
    public bool ReadsEverySample => EverySample || Minimum;

    /// <summary>Gets the numbers of each metric in a row, in order.</summary>
    public IReadOnlyList<HistoryStat> Stats => EverySample ? s_value : Minimum ? s_all : s_buckets;
}
