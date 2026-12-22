// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text.Json;
using Nalix.Dashboard.Application.History.Export;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.History.Export;
using Nalix.Dashboard.Domain.Metrics;

namespace Nalix.Dashboard.Infrastructure.Export;

/// <summary>
/// History as one JSON object: what it is, <c>columns</c>, <c>rows</c> of arrays in that order, and <c>summary</c>.
/// </summary>
internal sealed class JsonHistoryDocument(HistoryFileInfo info) : IHistoryDocument
{
    private readonly Utf8Writer _out = new();
    private bool _any;

    /// <inheritdoc/>
    public string ContentType => "application/json";

    /// <inheritdoc/>
    public string FileExtension => ".json";

    /// <inheritdoc/>
    public ReadOnlyMemory<byte> Pending => _out.Written;

    /// <inheritdoc/>
    public void ClearPending() => _out.Clear();

    /// <inheritdoc/>
    public void Begin()
    {
        HistoryExportRequest request = info.Request;
        _out.Write("{\"server\":"u8);
        TEXT(info.Server);
        _out.Write(",\"from\":\""u8);
        _out.Write(LOCAL(request.From), milliseconds: false);
        _out.Write("\",\"to\":\""u8);
        _out.Write(LOCAL(request.To), milliseconds: false);
        _out.Write("\",\"recordedEveryMs\":"u8);
        _out.Write(info.IntervalMs);
        _out.Write(",\"stepMs\":"u8);
        if (request.EverySample)
        {
            _out.Write("null"u8);
        }
        else
        {
            _out.Write(request.StepMs);
        }

        _out.Write(",\n\"metrics\":["u8);
        for (int m = 0; m < request.Metrics.Count; m++)
        {
            _out.Write(m == 0 ? "\n{\"path\":"u8 : ",\n{\"path\":"u8);
            TEXT(request.Metrics[m]);
            _out.Write(",\"name\":"u8);
            TEXT(info.Names[m]);
            _out.Write(",\"unit\":"u8);
            TEXT(MetricUnit.Of(request.Metrics[m]));
            _out.Write("}"u8);
        }

        _out.Write("],\n\"columns\":[\"time\""u8);
        foreach (string metric in request.Metrics)
        {
            foreach (HistoryStat stat in request.Stats)
            {
                _out.Write(","u8);
                TEXT(HistoryDocuments.Column(metric, stat));
            }
        }

        _out.Write("],\n\"rows\":["u8);
    }

    /// <inheritdoc/>
    public int AddRow(long time, ReadOnlySpan<double> values)
    {
        _out.Write(_any ? ",\n[\""u8 : "\n[\""u8);
        _any = true;
        _out.Write(LOCAL(time), info.Request.EverySample);
        _out.Write("\""u8);
        foreach (double value in values)
        {
            _out.Write(","u8);
            NUMBER(value);
        }

        _out.Write("]"u8);
        return 1;
    }

    /// <inheritdoc/>
    public void End(IReadOnlyList<MetricSummary> summary)
    {
        // Averages of buckets hide the lowest sample, so the key does not call it one.
        _out.Write("],\n\"summaryOf\":"u8);
        _out.Write(info.Request.ReadsEverySample ? "\"samples\""u8 : "\"averages\""u8);
        _out.Write(",\n\"summary\":["u8);
        for (int m = 0; m < summary.Count; m++)
        {
            MetricSummary metric = summary[m];
            _out.Write(m == 0 ? "\n{\"path\":"u8 : ",\n{\"path\":"u8);
            TEXT(metric.Path);
            _out.Write(info.Request.ReadsEverySample ? ",\"min\":"u8 : ",\"lowestAverage\":"u8);
            NUMBER(metric.Minimum);
            _out.Write(",\"average\":"u8);
            NUMBER(metric.Average);
            _out.Write(info.Request.ReadsEverySample ? ",\"p95\":"u8 : ",\"p95OfAverages\":"u8);
            NUMBER(metric.Percentile95);
            _out.Write(",\"max\":"u8);
            NUMBER(metric.Maximum);
            _out.Write("}"u8);
        }

        _out.Write("]}\n"u8);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
    }

    private DateTimeOffset LOCAL(long time) => TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(time), info.Zone);

    private void NUMBER(double value)
    {
        if (double.IsFinite(value))
        {
            _out.Write(value);
        }
        else
        {
            _out.Write("null"u8);
        }
    }

    private void TEXT(string text)
    {
        _out.Write("\""u8);
        _out.Write(JsonEncodedText.Encode(text).EncodedUtf8Bytes);
        _out.Write("\""u8);
    }
}
