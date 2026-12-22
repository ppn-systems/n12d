// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Diagnostics;
using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Metrics;

namespace Nalix.Dashboard.Application.Tests.Diagnostics;

/// <summary>
/// Tests for HealthMonitor.
/// </summary>
public sealed class HealthMonitorTests
{
    [Fact]
    public void Refresh_AnalysesOnceForEveryoneWhoAsks()
    {
        HealthMonitor monitor = new();
        MetricHistory history = new(60);
        Assert.True(monitor.Refresh(history, [], 100_000, 10), "first");
        Assert.Equal(HealthLevel.Healthy, monitor.Verdict.Level);
        Assert.False(monitor.Refresh(history, [], 100_000, 10), "someone else, same sample");
        Assert.False(monitor.Refresh(history, [], 104_000, 14), "too soon");
        Assert.Equal(100_000, monitor.AnalyzedAt);
        Assert.True(monitor.Refresh(history, [], 104_000, 14, force: true), "asked for");

        // An analysis of an empty history costs next to nothing, but a busy test machine can stall it.
        Assert.True(monitor.Refresh(history, [], 10_000_000, 20), "later");
    }

    [Fact]
    public void Refresh_FollowsEverySampleUntilThereIsAVerdict_AndANewHistory()
    {
        HealthMonitor monitor = new();
        MetricHistory history = new(60);
        for (int samples = 1; samples <= HealthVerdict.MinimumSamples; samples++)
        {
            Assert.True(monitor.Refresh(history, [], 1000 * samples, samples), "still collecting");
        }

        Assert.False(monitor.Refresh(history, [], 6000, 6), "settled");
        Assert.True(monitor.Refresh(new MetricHistory(60), [], 6000, 6), "cleared");
    }
}
