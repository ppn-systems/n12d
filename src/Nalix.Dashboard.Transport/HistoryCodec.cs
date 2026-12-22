// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Buffers;
using System.Globalization;
using System.Text.Json;
using Nalix.Dashboard.Domain.History;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Transport;

/// <summary>
/// Writes history queries and reads history answers in the JSON shape of <see cref="RuntimeObservationHistory"/>.
/// </summary>
public static class HistoryCodec
{
    /// <summary>Writes a query; an empty metric list asks for the catalog.</summary>
    /// <param name="from">Range start, Unix milliseconds.</param>
    /// <param name="to">Range end, Unix milliseconds.</param>
    /// <param name="points">Maximum buckets per metric.</param>
    /// <param name="metrics">Metric paths.</param>
    /// <returns>The UTF-8 JSON.</returns>
    public static ReadOnlyMemory<byte> WriteQuery(long from, long to, int points, IReadOnlyList<string> metrics)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        ArrayBufferWriter<byte> query = new(256);
        using (Utf8JsonWriter writer = new(query))
        {
            writer.WriteStartObject();
            writer.WriteNumber(RuntimeObservationHistory.From, from);
            writer.WriteNumber(RuntimeObservationHistory.To, to);
            if (metrics.Count > 0)
            {
                writer.WriteNumber(RuntimeObservationHistory.Points, points);
                writer.WriteStartArray(RuntimeObservationHistory.Metrics);
                foreach (string metric in metrics)
                {
                    writer.WriteStringValue(metric);
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        return query.WrittenMemory;
    }

    /// <summary>Reads a catalog answer.</summary>
    /// <param name="utf8">The UTF-8 JSON.</param>
    /// <returns>The catalog.</returns>
    public static HistoryCatalog ReadCatalog(ReadOnlyMemory<byte> utf8)
    {
        using JsonDocument json = JsonDocument.Parse(utf8);
        JsonElement root = json.RootElement;

        List<HistoryDay> days = [];
        foreach (JsonElement day in root.GetProperty(RuntimeObservationHistory.Days).EnumerateArray())
        {
            days.Add(new HistoryDay(
                DateOnly.ParseExact(day.GetProperty("date").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                day.GetProperty(RuntimeObservationHistory.From).GetInt64(),
                day.GetProperty(RuntimeObservationHistory.To).GetInt64(),
                day.GetProperty("samples").GetInt32(),
                day.GetProperty("bytes").GetInt64()));
        }

        List<string> metrics = [];
        foreach (JsonElement metric in root.GetProperty(RuntimeObservationHistory.Metrics).EnumerateArray())
        {
            metrics.Add(metric.GetString()!);
        }

        return new HistoryCatalog(root.GetProperty(RuntimeObservationHistory.Interval).GetInt64(), days, metrics);
    }

    /// <summary>Reads a series answer.</summary>
    /// <param name="utf8">The UTF-8 JSON.</param>
    /// <param name="metrics">The metrics asked for; the result keeps their order and omits those not answered.</param>
    /// <returns>The series.</returns>
    public static HistorySeries ReadSeries(ReadOnlyMemory<byte> utf8, IReadOnlyList<string> metrics)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        using JsonDocument json = JsonDocument.Parse(utf8);
        JsonElement root = json.RootElement;

        JsonElement timesElement = root.GetProperty(RuntimeObservationHistory.Times);
        long[] times = new long[timesElement.GetArrayLength()];
        int index = 0;
        foreach (JsonElement time in timesElement.EnumerateArray())
        {
            times[index++] = time.GetInt64();
        }

        JsonElement series = root.GetProperty(RuntimeObservationHistory.Series);
        List<HistoryMetric> result = new(metrics.Count);
        foreach (string name in metrics)
        {
            if (series.TryGetProperty(name, out JsonElement metric))
            {
                result.Add(new HistoryMetric(name, VALUES(metric.GetProperty(RuntimeObservationHistory.Average)), VALUES(metric.GetProperty(RuntimeObservationHistory.Maximum))));
            }
        }

        return new HistorySeries(
            root.GetProperty(RuntimeObservationHistory.From).GetInt64(),
            root.GetProperty(RuntimeObservationHistory.To).GetInt64(),
            root.GetProperty(RuntimeObservationHistory.Step).GetInt64(),
            times,
            result);
    }

    private static double[] VALUES(JsonElement array)
    {
        double[] values = new double[array.GetArrayLength()];
        int index = 0;
        foreach (JsonElement value in array.EnumerateArray())
        {
            values[index++] = value.ValueKind == JsonValueKind.Number ? value.GetDouble() : double.NaN;
        }

        return values;
    }
}
