// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Controls;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Pages.Shared;

namespace Nalix.Dashboard.Pages.Tests;

/// <summary>
/// Tests for <see cref="ChartWindow.SliceUpTo"/>.
/// </summary>
public sealed class ChartWindowTests
{
    [Fact]
    public void ALineWithoutAValueNow_EndsBeforeNowAndReadsNothingAfter()
    {
        MetricSeries series = new("Dispatch.PipelineMetrics.P95TimeMs", 10);
        series.Add(1000, 30);
        series.Add(2000, 40);

        UiChartSeries line = ChartWindow.SliceUpTo(series, "P95", 1, 300, 60_000);

        Assert.Equal(40, line.At(2000));
        Assert.True(double.IsNaN(line.At(20_000)), "in between");
        Assert.True(double.IsNaN(line.At(60_000)), "now");
    }

    [Fact]
    public void TheWindowIsCountedFromNow()
    {
        MetricSeries series = new("Dispatch.PipelineMetrics.P95TimeMs", 10);
        series.Add(1000, 30);

        Assert.Equal([400_000L], ChartWindow.SliceUpTo(series, "P95", 1, 300, 400_000).Times.ToArray());
        Assert.Equal([400_000L], ChartWindow.SliceUpTo(null, "P95", 1, 0, 400_000).Times.ToArray());
    }

    [Fact]
    public void ALineWithAValueNow_IsAsItWas()
    {
        MetricSeries series = new("Dispatch.PipelineMetrics.P95TimeMs", 10);
        series.Add(1000, 30);

        Assert.Equal([30d], ChartWindow.SliceUpTo(series, "P95", 1, 300, 1000).Values.ToArray());
    }
}
