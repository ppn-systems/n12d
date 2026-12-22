// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.History.Export;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.History.Export;
using Nalix.Dashboard.Domain.Metrics;

namespace Nalix.Dashboard.Infrastructure.Export;

/// <summary>
/// History as CSV, with one column per metric or one row per time and metric.
/// </summary>
/// <remarks>
/// UTF-8 with a byte-order mark, which Excel needs and pandas skips. Times carry their offset and units stand in the header, so
/// that every other cell is a plain number.
/// </remarks>
internal sealed class CsvHistoryDocument(HistoryFileInfo info, bool oneMetricPerRow) : IHistoryDocument
{
    private readonly Utf8Writer _out = new();
    private readonly HistoryExportRequest _request = info.Request;
    private readonly string[] _metrics = [.. info.Request.Metrics.Select(static m => "," + CsvCell.Of(m))];
    private readonly string[] _units = [.. info.Request.Metrics.Select(static m => "," + MetricUnit.Of(m) + "\n")];

    /// <inheritdoc/>
    public string ContentType => "text/csv;charset=utf-8";

    /// <inheritdoc/>
    public string FileExtension => ".csv";

    /// <inheritdoc/>
    public ReadOnlyMemory<byte> Pending => _out.Written;

    /// <inheritdoc/>
    public void ClearPending() => _out.Clear();

    /// <inheritdoc/>
    public void Begin()
    {
        _out.Write("\uFEFFtime"u8);
        if (oneMetricPerRow)
        {
            _out.Write(",metric"u8);
            foreach (HistoryStat stat in _request.Stats)
            {
                _out.Write(stat switch { HistoryStat.Average => ",avg"u8, HistoryStat.Minimum => ",min"u8, HistoryStat.Maximum => ",max"u8, HistoryStat.Value or _ => ",value"u8 });
            }

            _out.Write(",unit\n"u8);
            return;
        }

        foreach (string metric in _request.Metrics)
        {
            string unit = MetricUnit.Of(metric);
            foreach (HistoryStat stat in _request.Stats)
            {
                string name = HistoryDocuments.Column(metric, stat);
                _out.Write("," + CsvCell.Of(unit.Length == 0 ? name : $"{name} [{unit}]"));
            }
        }

        _out.Write("\n"u8);
    }

    /// <inheritdoc/>
    public int AddRow(long time, ReadOnlySpan<double> values)
    {
        DateTimeOffset local = TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(time), info.Zone);
        if (!oneMetricPerRow)
        {
            _out.Write(local, _request.EverySample);
            NUMBERS(values);
            _out.Write("\n"u8);
            return 1;
        }

        int rows = 0;
        int width = _request.Stats.Count;
        for (int m = 0; m < _metrics.Length; m++)
        {
            ReadOnlySpan<double> numbers = values.Slice(m * width, width);

            // A row without a number says nothing in this shape: the gap is the missing row.
            if (double.IsNaN(numbers[0]))
            {
                continue;
            }

            _out.Write(local, _request.EverySample);
            _out.Write(_metrics[m]);
            NUMBERS(numbers);
            _out.Write(_units[m]);
            rows++;
        }

        return rows;
    }

    /// <inheritdoc/>
    public void End(IReadOnlyList<MetricSummary> summary)
    {
        // Anything below the rows would be read as data; the dialog offers the summary as a file of its own.
    }

    /// <inheritdoc/>
    public void Dispose()
    {
    }

    private void NUMBERS(ReadOnlySpan<double> values)
    {
        foreach (double value in values)
        {
            _out.Write(","u8);
            if (double.IsFinite(value))
            {
                _out.Write(value);
            }
        }
    }
}
