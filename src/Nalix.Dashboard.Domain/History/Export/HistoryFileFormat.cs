// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.History.Export;

/// <summary>
/// The files recorded history can be exported to.
/// </summary>
public enum HistoryFileFormat : byte
{
    /// <summary>An Excel workbook: real dates, numbers that no regional setting misreads, and a summary sheet.</summary>
    Excel,

    /// <summary>CSV with one column per metric.</summary>
    CsvWide,

    /// <summary>CSV with one row per time and metric.</summary>
    CsvLong,

    /// <summary>JSON with a description, the rows and the summary.</summary>
    Json
}
