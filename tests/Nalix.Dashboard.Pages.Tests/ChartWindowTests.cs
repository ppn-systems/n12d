// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Controls;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Pages.Shared;
using Nalix.Dashboard.TestKit;

namespace Nalix.Dashboard.Pages.Tests;

/// <summary>
/// Tests for the lines of <see cref="ChartWindow"/> that end now.
/// </summary>
public sealed class ChartWindowTests
{
    [Fact]
    public void ALineWithoutAValueNow_EndsBeforeNowAndReadsNothingAfter()
    {
        MetricSeries series = new("Dispatch.PipelineMetrics.P95TimeMs", 10);
        series.Add(1000, 30);
        series.Add(2000, 40);

        UiChartSeries line = ChartWindow.SliceUpTo(series, "P95", 1, 300, 60_000, isCurrent: false);

        Assert.Equal(40, line.At(2000));
        Assert.True(double.IsNaN(line.At(20_000)), "in between");
        Assert.True(double.IsNaN(line.At(60_000)), "now");
    }

    [Fact]
    public void TheWindowIsCountedFromNow()
    {
        MetricSeries series = new("Dispatch.PipelineMetrics.P95TimeMs", 10);
        series.Add(1000, 30);

        Assert.Equal([400_000L], ChartWindow.SliceUpTo(series, "P95", 1, 300, 400_000, isCurrent: false).Times.ToArray());
        Assert.Equal([400_000L], ChartWindow.SliceUpTo(null, "P95", 1, 0, 400_000, isCurrent: false).Times.ToArray());
    }

    [Fact]
    public void ALineWithAValueNow_IsAsItWas()
    {
        MetricSeries series = new("Dispatch.PipelineMetrics.P95TimeMs", 10);
        series.Add(1000, 30);

        Assert.Equal([30d], ChartWindow.SliceUpTo(series, "P95", 1, 300, 1000, isCurrent: true).Values.ToArray());
    }

    // A section nobody watches is not in every sample, and its values are as current as they were.
    [Fact]
    public void ALineThatIsCurrentButOlderThanTheLatestSample_HasNoGap()
    {
        MetricSeries series = new("Tasks.WorkersRunning", 10);
        series.Add(1000, 3);

        UiChartSeries line = ChartWindow.SliceUpTo(series, "Workers", 1, 300, 60_000, isCurrent: true);

        Assert.Equal([3d], line.Values.ToArray());
        Assert.Equal(3, line.Current);
    }

    [Fact]
    public void TheRateOfACounterThatStopped_EndsBeforeNowAndReadsNothingAfter()
    {
        MetricHistory history = new(10);
        for (int i = 1; i <= 3; i++)
        {
            history.Record(ReportFixtures.Snapshot(i * 1000L, "{\"Sessions\":{\"TotalStoresAttempted\":" + (i * 20) + "}}"), 1000);
        }

        history.Record(ReportFixtures.Snapshot(4000, """{"Sessions":{"TotalStoresAttempted":null}}"""), 1000);
        history.Record(ReportFixtures.Snapshot(5000, """{"Sessions":{}}"""), 1000);
        CounterRate rate = history.Rate("Sessions.TotalStoresAttempted")!;

        UiChartSeries line = ChartWindow.SliceUpTo(rate, "Stores", 1, 300, history.LatestTime);

        Assert.True(double.IsNaN(line.Current), "now");
        Assert.True(double.IsNaN(line.At(4000)), "in between");
        Assert.False(double.IsNaN(line.At(3000)), "the last rate there was");
    }
}
