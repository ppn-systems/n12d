// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.History.Export;
using Nalix.Dashboard.Domain.History;
using Nalix.Dashboard.Domain.History.Export;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Application.Tests.History.Export;

/// <summary>
/// Tests for HistoryExportForm.
/// </summary>
public sealed class HistoryExportFormTests
{
    private const long Day = 86_400_000;
    private static readonly DateTimeOffset s_now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Load_StartsWithAPlanForTheRangeOnScreen()
    {
        HistoryExportForm form = LOADED(3);
        Assert.Null(form.Problem);
        Assert.Equal(["Process.CpuPercent"], form.Request!.Metrics);
        Assert.Equal(s_now.ToUnixTimeMilliseconds(), form.Request.To);
        Assert.Equal([1, 2, 3], form.Lengths);
        Assert.Equal([60_000, 300_000, 3_600_000], form.Steps);
    }

    [Fact]
    public void Choice_IsPlannedBeforeItIsAnnounced()
    {
        HistoryExportForm form = LOADED(3);
        long? announced = null;
        form.Changed += () => announced = form.Request?.StepMs;
        form.SetStep(300_000);
        Assert.Equal(300_000, announced);
    }

    [Fact]
    public void LastDays_StartsAtMidnight()
    {
        HistoryExportForm form = LOADED(3);
        form.SetPeriod(HistoryExportPeriod.LastDays(2));
        Assert.Equal(new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds(), form.Request!.From);
    }

    [Fact]
    public void Choices_ThatCannotBeExported_SayWhy()
    {
        HistoryExportForm form = LOADED(3);
        form.SetPeriod(HistoryExportPeriod.Between(form.Dates[1], form.Dates[0]));
        Assert.Equal(NoticeCode.RangeReversed, form.Problem!.Code);
        form.SetPeriod(HistoryExportPeriod.OnScreen);
        form.Toggle(MetricGroup.CpuMemory);
        Assert.Equal(NoticeCode.ExportNoMetrics, form.Problem!.Code);
        Assert.Null(form.Request);
    }

    [Fact]
    public void Excel_WithTooManyRows_IsRefused_AndCsvIsNot()
    {
        HistoryExportForm form = LOADED(130);
        form.SetPeriod(HistoryExportPeriod.LastDays(130));
        Assert.Equal(NoticeCode.ExportTooLong, form.Problem!.Code);
        form.SetFormat(HistoryFileFormat.CsvWide);
        Assert.Null(form.Problem);
    }

    [Fact]
    public void Load_Again_KeepsChoicesThatStillExist()
    {
        HistoryExportForm form = LOADED(5);
        form.SetStep(300_000);
        form.SetPeriod(HistoryExportPeriod.LastDays(3));
        form.Load(CATALOG(4), [], HistoryRange.Ending(TimeSpan.FromHours(1)));
        Assert.Equal((3, 300_000), (form.Period.Days, form.StepMs));
        form.Load(CATALOG(2), [], HistoryRange.Ending(TimeSpan.FromHours(1)));
        Assert.Equal(HistoryExportPeriod.OnScreen, form.Period);
    }

    private static HistoryExportForm LOADED(int days)
    {
        HistoryExportForm form = new(new Clock());
        form.Load(CATALOG(days), ["Process.CpuPercent"], HistoryRange.Ending(TimeSpan.FromHours(1)));
        return form;
    }

    private static HistoryCatalog CATALOG(int days)
    {
        long today = s_now.ToUnixTimeMilliseconds() / Day * Day;
        return new HistoryCatalog(10_000, [.. Enumerable.Range(1 - days, days).Select(d => new HistoryDay(
            DateOnly.FromDateTime(s_now.UtcDateTime).AddDays(d), today + (d * Day), d == 0 ? s_now.ToUnixTimeMilliseconds() : today + (d * Day) + Day - 10_000, d == 0 ? 4321 : 8640, 1))],
            ["Connections.TotalConnections", "Process.CpuPercent"]);
    }

    private sealed class Clock : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => s_now;
    }
}
