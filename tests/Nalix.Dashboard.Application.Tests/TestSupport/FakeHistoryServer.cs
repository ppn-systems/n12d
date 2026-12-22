// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.History;

namespace Nalix.Dashboard.Application.Tests.TestSupport;

/// <summary>
/// Answers history queries the way <c>HistoryQuery</c> of Nalix.Observability does, from samples in memory.
/// </summary>
internal sealed class FakeHistoryServer : IHistoryReader
{
    public SortedDictionary<long, Dictionary<string, float>> Samples { get; } = [];

    public long IntervalMs { get; init; } = 10_000;

    public int Budget { get; init; } = HistoryPayload.DefaultBudget;

    public List<(long From, long To, int Points, int Metrics)> Queries { get; } = [];

    /// <summary>Gets or sets what happens before a query is answered; the argument counts the queries.</summary>
    public Func<int, Task>? Before { get; set; }

    public Task<HistoryCatalog> GetHistoryCatalogAsync(long from, long to, CancellationToken ct)
    {
        HistoryDay[] days = [.. Samples.Keys.GroupBy(DayOf).Where(d => d.Key >= DayOf(from) && d.Key <= DayOf(to))
            .Select(static d => new HistoryDay(d.Key, d.Min(), d.Max(), d.Count(), 1))];
        return Task.FromResult(new HistoryCatalog(IntervalMs, days, [.. Samples.Values.SelectMany(static s => s.Keys).Distinct().Order(StringComparer.Ordinal)]));
    }

    public async Task<HistorySeries> GetHistoryAsync(long from, long to, int points, IReadOnlyList<string> metrics, CancellationToken ct)
    {
        Queries.Add((from, to, points, metrics.Count));
        if (Before is not null)
        {
            await Before(Queries.Count);
        }

        ct.ThrowIfCancellationRequested();
        points = Math.Min(Math.Clamp(points, 1, HistoryPayload.MaxPoints), HistoryPayload.FitPoints(metrics.Count, HistoryPayload.NameBytes(metrics), Budget));
        long step = Math.Max(1, (to - from + points - 1) / points);
        int buckets = (int)Math.Min(points, ((to - from) / step) + 1);
        KeyValuePair<long, Dictionary<string, float>>[] inside = [.. Samples.Where(s => s.Key >= from && s.Key <= to)];
        HistoryMetric[] result = [.. metrics.Select(metric =>
        {
            double[] average = new double[buckets];
            double[] maximum = new double[buckets];
            Array.Fill(average, double.NaN);
            Array.Fill(maximum, double.NaN);
            foreach (IGrouping<int, float> bucket in inside.Where(s => s.Value.ContainsKey(metric))
                .GroupBy(s => (int)Math.Min(buckets - 1, (s.Key - from) / step), s => s.Value[metric]))
            {
                average[bucket.Key] = (float)(bucket.Sum(static v => (double)v) / bucket.Count());
                maximum[bucket.Key] = bucket.Max();
            }

            return new HistoryMetric(metric, average, maximum);
        })];
        return new HistorySeries(from, to, step, [.. Enumerable.Range(0, buckets).Select(b => from + (b * step))], result);
    }

    /// <summary>Records samples at a fixed rate, late by a few milliseconds each, like a timer.</summary>
    public void Record(long from, long to, params string[] metrics)
    {
        Random random = new(7);
        int n = Samples.Count;
        for (long time = from; time <= to; time += IntervalMs)
        {
            Dictionary<string, float> sample = [];
            for (int m = 0; m < metrics.Length; m++)
            {
                sample[metrics[m]] = metrics[m].EndsWith("UptimeMs", StringComparison.Ordinal) ? time - from + 1 : (n * 10) + m;
            }

            Samples[time + random.Next(0, 12)] = sample;
            n++;
        }
    }

    private static DateOnly DayOf(long time) => DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(time).UtcDateTime);
}
