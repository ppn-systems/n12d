// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.Recording;

namespace Nalix.Dashboard.Infrastructure.Export;

/// <summary>
/// <see cref="IRecordingExporter"/> writing UTF-8 CSV.
/// </summary>
public sealed class CsvRecordingExporter : IRecordingExporter
{
    /// <inheritdoc/>
    public string ContentType => "text/csv";

    /// <inheritdoc/>
    public string FileExtension => ".csv";

    /// <inheritdoc/>
    public byte[] Export(RecordingTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        CsvBuilder csv = new(table.Columns);
        double[] row = new double[table.Columns.Count];
        for (int i = 0; i < table.RowCount; i++)
        {
            long time = table.CopyRow(i, row);
            csv.AddRow(time, row);
        }

        return csv.ToUtf8();
    }
}
