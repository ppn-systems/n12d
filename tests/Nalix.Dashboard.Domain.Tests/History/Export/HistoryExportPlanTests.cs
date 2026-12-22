// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.History;
using Nalix.Dashboard.Domain.History.Export;

namespace Nalix.Dashboard.Domain.Tests.History.Export;

/// <summary>
/// Tests for HistoryExportPlan and HistoryPieces.
/// </summary>
public sealed class HistoryExportPlanTests
{
    private const long Day = 86_400_000;
    private const long Hour = 3_600_000;

    [Fact]
    public void EverySample_CentresBucketsOnTheFirstSampleOfEachDay()
    {
        HistoryExportPlan plan = HistoryExportPlan.Create(Catalog(7), Request(0), 0);
        Assert.Equal(7, plan.Segments.Count);
        Assert.Equal(60_480, plan.Rows);
        Assert.All(plan.Segments.Select(static (s, i) => (s, i)), static x => Assert.Equal((x.i * Day) + 3000 - 5000, x.s.From));
        Assert.True(plan.Segments.Zip(plan.Segments.Skip(1)).All(static p => p.First.Last < p.Second.From), "no overlap");
    }

    [Fact]
    public void Averages_JoinDaysThatShareABucket()
    {
        HistoryExportPlan plan = HistoryExportPlan.Create(Catalog(7), Request(Hour), 0);
        HistorySegment only = Assert.Single(plan.Segments);
        Assert.Equal((0L, 168L, 168L), (only.From, only.Buckets, plan.Rows));
    }

    [Fact]
    public void Averages_StartOnTheLocalClock()
    {
        HistoryExportPlan plan = HistoryExportPlan.Create(Catalog(1), Request(Hour), (5 * Hour) + (Hour / 2));
        Assert.Equal(-Hour / 2, plan.Segments[0].From);
    }

    [Fact]
    public void Minimum_ReadsStepsThatFitTheBucket()
    {
        HistoryCatalog odd = new(7000, [new HistoryDay(new DateOnly(1970, 1, 1), 0, Day - 1, 12_342, 1)], []);
        HistoryExportPlan plan = HistoryExportPlan.Create(odd, Request(60_000) with { Minimum = true }, 0);
        Assert.Equal(6000, plan.Segments[0].StepMs);
    }

    [Fact]
    public void EverySample_DayRecordedMoreOften_IsReadFiner()
    {
        HistoryCatalog changed = new(10_000, [new HistoryDay(new DateOnly(1970, 1, 1), 0, Day - 1, 43_200, 1)], []);
        Assert.Equal(2000, HistoryExportPlan.Create(changed, Request(0), 0).Segments[0].StepMs);
    }

    [Fact]
    public void Outside_IsEmpty()
        => Assert.Equal(0, HistoryExportPlan.Create(Catalog(2), Request(0) with { From = 5 * Day, To = 6 * Day }, 0).Rows);

    [Fact]
    public void ExceedsSpreadsheet_CountsRowsAsWritten()
    {
        HistoryExportRequest wide = Request(0) with { Metrics = [.. Enumerable.Range(0, 20).Select(static i => "m" + i)] };
        Assert.False(HistoryExportPlan.Create(Catalog(7), wide, 0).ExceedsSpreadsheet);
        Assert.True(HistoryExportPlan.Create(Catalog(7), wide with { Format = HistoryFileFormat.CsvLong }, 0).ExceedsSpreadsheet);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(33)]
    [InlineData(200)]
    public void Pieces_KeepEveryMetricOnceAndFitTheServer(int count)
    {
        string[] metrics = [.. Enumerable.Range(0, count).Select(static i => "Section.Metric" + i)];
        HistoryPieces pieces = HistoryPieces.For(metrics, HistoryPayload.DefaultBudget);
        Assert.Equal(metrics, pieces.Groups.SelectMany(static g => g));
        Assert.All(pieces.Groups, g =>
        {
            Assert.InRange(g.Count, 1, HistoryPayload.MaxMetrics);
            Assert.True(pieces.Points <= HistoryPayload.FitPoints(g.Count, HistoryPayload.NameBytes(g), HistoryPayload.DefaultBudget), "fits");
        });
    }

    [Theory]
    [InlineData(7 * Day, 10_000, 600, 20 * 60_000)]
    [InlineData(Day, 10_000, 600, 5 * 60_000)]
    [InlineData(Hour, 10_000, 600, 10_000)]
    [InlineData(400 * Day, 10_000, 100, 5 * Day)]
    public void Step_IsRound(long length, long interval, int points, long expected)
    {
        long step = HistoryStep.For(length, interval, points);
        Assert.Equal(expected, step);
        Assert.True((length / step) + 2 <= points, "fits");
    }

    private static HistoryExportRequest Request(long step) => new(["m"], 0, 1000 * Day, step, false, HistoryFileFormat.CsvWide);

    // A sample every 10 s, the first one 3 s into the day.
    private static HistoryCatalog Catalog(int days)
        => new(10_000, [.. Enumerable.Range(0, days).Select(static d => new HistoryDay(new DateOnly(1970, 1, 1).AddDays(d), (d * Day) + 3000, (d * Day) + Day - 7000, 8640, 1))], []);
}
