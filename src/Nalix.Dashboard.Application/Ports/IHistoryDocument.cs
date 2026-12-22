// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.History.Export;

namespace Nalix.Dashboard.Application.Ports;

/// <summary>
/// Turns exported history into the bytes of a file, row by row.
/// </summary>
/// <remarks>Call <see cref="Begin"/>, <see cref="AddRow"/> for each row and <see cref="End"/>, and take <see cref="Pending"/> in between.</remarks>
public interface IHistoryDocument : IDisposable
{
    /// <summary>Gets the MIME type.</summary>
    string ContentType { get; }

    /// <summary>Gets the file extension, including the dot.</summary>
    string FileExtension { get; }

    /// <summary>Gets the bytes written since the last <see cref="ClearPending"/>.</summary>
    ReadOnlyMemory<byte> Pending { get; }

    /// <summary>Drops the pending bytes after they were stored.</summary>
    void ClearPending();

    /// <summary>Writes what stands before the rows.</summary>
    void Begin();

    /// <summary>Writes the numbers of one time.</summary>
    /// <param name="time">The time, Unix milliseconds.</param>
    /// <param name="values">For each metric its numbers in the order of the request's stats; NaN leaves a gap.</param>
    /// <returns>The rows this became in the file.</returns>
    int AddRow(long time, ReadOnlySpan<double> values);

    /// <summary>Writes what stands after the rows.</summary>
    /// <param name="summary">One summary per metric.</param>
    void End(IReadOnlyList<MetricSummary> summary);
}
