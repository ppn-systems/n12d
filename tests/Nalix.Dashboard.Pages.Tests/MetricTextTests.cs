// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Controls.Localization;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Pages.Shared;
using Nalix.Dashboard.TestKit;
using PageTexts = Nalix.Dashboard.Pages.Resources.Language;

namespace Nalix.Dashboard.Pages.Tests;

/// <summary>
/// Tests for <see cref="MetricText"/> and the names of fields.
/// </summary>
public sealed class MetricTextTests
{
    [Fact]
    public void RateText_OfACounterOfTime_IsATimePerSecond()
    {
        MetricHistory history = new(10);
        history.Record(ReportFixtures.Snapshot(0, """{"Process":{"UptimeMs":1209600000,"CpuTimeMs":0}}"""), 1000);
        history.Record(ReportFixtures.Snapshot(1000, """{"Process":{"UptimeMs":1209601000,"CpuTimeMs":500}}"""), 1000);
        CounterRate rate = history.Rate("Process.CpuTimeMs")!;

        Assert.Equal("500 ms/s", new ResxStringLocalizer<PageTexts>(new UiLanguage()).RateText(rate, "CpuTimeMs")(rate.PerSecond.Latest));
    }

    [Fact]
    public void PendingPost_IsWorkThatFollowsASend()
    {
        UiLanguage language = new();
        Assert.True(language.Set("vi"));

        Assert.Equal("Chờ xử lý sau khi gửi", new FieldNames(language).Of("PendingPost"));
    }
}
