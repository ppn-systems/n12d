// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.History.Export;

/// <summary>
/// One exported metric in four numbers.
/// </summary>
/// <param name="Path">The metric path.</param>
/// <param name="Count">How many numbers it is made of.</param>
/// <param name="Minimum">The lowest number.</param>
/// <param name="Average">The mean.</param>
/// <param name="Percentile95">The number that 95 % of the others do not exceed, interpolated as spreadsheets do.</param>
/// <param name="Maximum">The highest sample, also when the other numbers are averages.</param>
public sealed record MetricSummary(string Path, long Count, double Minimum, double Average, double Percentile95, double Maximum);
