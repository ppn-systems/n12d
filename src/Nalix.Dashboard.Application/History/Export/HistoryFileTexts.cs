// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Application.History.Export;

/// <summary>
/// The words inside an exported file, in the language of the user.
/// </summary>
/// <param name="Data">The sheet of the rows.</param>
/// <param name="Summary">The sheet of the summary.</param>
/// <param name="Notes">The sheet that explains the file.</param>
/// <param name="Time">The time column.</param>
/// <param name="Metric">The metric column.</param>
/// <param name="Path">The column of the metric's path on the server.</param>
/// <param name="Unit">The unit column.</param>
/// <param name="Minimum">The lowest number of a metric.</param>
/// <param name="Average">The average.</param>
/// <param name="Percentile95">The 95th percentile.</param>
/// <param name="Maximum">The highest number.</param>
/// <param name="ShortAverage">The average, as part of a column title.</param>
/// <param name="ShortMinimum">The minimum, as part of a column title.</param>
/// <param name="ShortMaximum">The maximum, as part of a column title.</param>
/// <param name="Explanation">What a reader has to know, one sentence a line.</param>
public sealed record HistoryFileTexts(
    string Data, string Summary, string Notes, string Time, string Metric, string Path, string Unit,
    string Minimum, string Average, string Percentile95, string Maximum,
    string ShortAverage, string ShortMinimum, string ShortMaximum, IReadOnlyList<string> Explanation);
