// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.History.Export;

namespace Nalix.Dashboard.Application.History.Export;

/// <summary>
/// A finished export.
/// </summary>
/// <param name="FileName">The name of the saved file.</param>
/// <param name="Rows">The rows of data.</param>
/// <param name="Bytes">The file size.</param>
/// <param name="Requests">The requests it took.</param>
/// <param name="SharedBuckets">
/// The buckets that hold more than one sample although every sample was asked for: the server recorded them too close together
/// to tell apart, for example around a restart. Their number is an average.
/// </param>
/// <param name="Summary">One summary per metric.</param>
/// <param name="Elapsed">How long it took.</param>
public sealed record HistoryExportResult(
    string FileName, long Rows, long Bytes, int Requests, int SharedBuckets, IReadOnlyList<MetricSummary> Summary, TimeSpan Elapsed);
