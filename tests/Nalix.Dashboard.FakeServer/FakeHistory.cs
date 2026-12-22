// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.FakeServer;

/// <summary>
/// Recorded history in the JSON shapes of <see cref="RuntimeObservationHistory"/>: today and the two days before, a
/// gentle wave around the value in the live report.
/// </summary>
/// <param name="reports">The live reports.</param>
public sealed class FakeHistory(FakeReports reports)
{
    private const long IntervalMs = 5000;
    private const long DayMs = 86_400_000;
    private const int Days = 3;
    private const int MaxPoints = 2000;
    private const int BytesPerSample = 48;

    private static readonly string[] s_metrics =
    [
        "Process.CpuPercent",
        "Process.WorkingSetBytes",
        "Process.ManagedHeapBytes",
        "Process.AllocationBytesPerSecond",
        "Process.GcPerSecond",
        "Process.ThreadPoolThreads",
        "Connections.TotalConnections",
        "Connections.IngressBytesPerSecond",
        "Connections.EgressBytesPerSecond",
        "Dispatch.TotalPackets",
        "Dispatch.PipelineMetrics.AverageTimeMs",
    ];

    /// <summary>Answers a query.</summary>
    /// <param name="query">The UTF-8 JSON query.</param>
    /// <param name="now">The current time, Unix milliseconds.</param>
    /// <returns>The UTF-8 JSON answer, or <see langword="null"/> when the query is malformed.</returns>
    public byte[]? Answer(ReadOnlyMemory<byte> query, long now)
    {
        try
        {
            using JsonDocument json = JsonDocument.Parse(query);
            JsonElement root = json.RootElement;
            long from = root.GetProperty(RuntimeObservationHistory.From).GetInt64();
            long to = root.GetProperty(RuntimeObservationHistory.To).GetInt64();
            if (from < 0 || to <= from)
            {
                return null;
            }

            string[] metrics = root.TryGetProperty(RuntimeObservationHistory.Metrics, out JsonElement names)
                ? [.. names.EnumerateArray().Select(static name => name.GetString()!)]
                : [];
            JsonObject answer = metrics.Length == 0
                ? CATALOG(from, to, now)
                : SERIES(from, to, Math.Clamp(root.GetProperty(RuntimeObservationHistory.Points).GetInt32(), 1, MaxPoints), metrics, now);
            return JsonSerializer.SerializeToUtf8Bytes(answer);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private static long FIRST_DAY(long now) => (now - (now % DayMs)) - ((Days - 1) * DayMs);

    private static JsonObject CATALOG(long from, long to, long now)
    {
        JsonArray days = [];
        for (long start = FIRST_DAY(now); start <= now; start += DayMs)
        {
            long end = Math.Min(start + DayMs - IntervalMs, now);
            if (end < from || start > to)
            {
                continue;
            }

            long samples = ((end - start) / IntervalMs) + 1;
            days.Add(new JsonObject
            {
                ["date"] = DateTimeOffset.FromUnixTimeMilliseconds(start).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                [RuntimeObservationHistory.From] = start,
                [RuntimeObservationHistory.To] = end,
                ["samples"] = samples,
                ["bytes"] = samples * BytesPerSample,
            });
        }

        return new JsonObject
        {
            [RuntimeObservationHistory.Interval] = IntervalMs,
            [RuntimeObservationHistory.Days] = days,
            [RuntimeObservationHistory.Metrics] = new JsonArray([.. s_metrics.Select(static name => JsonValue.Create(name))]),
        };
    }

    private JsonObject SERIES(long from, long to, int points, string[] metrics, long now)
    {
        long step = Math.Max(1, (to - from + points - 1) / points);
        long first = FIRST_DAY(now);
        JsonArray times = [];
        for (long time = from; time < to; time += step)
        {
            times.Add(time);
        }

        JsonObject series = [];
        foreach (string metric in metrics.Where(static metric => s_metrics.Contains(metric)))
        {
            // The rates are worked out from counters, so no report has them.
            double level = reports.Find(metric) ?? 25;
            JsonArray average = [];
            JsonArray maximum = [];
            for (long time = from; time < to; time += step)
            {
                bool recorded = time + step > first && time <= now;
                double value = level * (1 + (0.2 * Math.Sin(time / 3_600_000d)));
                average.Add(recorded ? Math.Round(value, 2) : null);
                maximum.Add(recorded ? Math.Round(value * 1.1, 2) : null);
            }

            series[metric] = new JsonObject
            {
                [RuntimeObservationHistory.Average] = average,
                [RuntimeObservationHistory.Maximum] = maximum,
            };
        }

        return new JsonObject
        {
            [RuntimeObservationHistory.From] = from,
            [RuntimeObservationHistory.To] = to,
            [RuntimeObservationHistory.Step] = step,
            [RuntimeObservationHistory.Times] = times,
            [RuntimeObservationHistory.Series] = series,
        };
    }
}
