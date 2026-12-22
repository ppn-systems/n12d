// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.History.Export;
using Nalix.Dashboard.Domain.History.Export;

namespace Nalix.Dashboard.Application.Ports;

/// <summary>
/// Creates the files history is exported to.
/// </summary>
public interface IHistoryDocuments
{
    /// <summary>Creates an empty file.</summary>
    /// <param name="info">What the file describes.</param>
    /// <returns>The file.</returns>
    IHistoryDocument Create(HistoryFileInfo info);

    /// <summary>Renders the summary alone as CSV.</summary>
    /// <param name="info">What the summary describes.</param>
    /// <param name="summary">One summary per metric.</param>
    /// <returns>The file bytes.</returns>
    byte[] Summarize(HistoryFileInfo info, IReadOnlyList<MetricSummary> summary);
}
