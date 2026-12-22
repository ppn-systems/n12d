// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.History;

namespace Nalix.Dashboard.Domain.Tests.History;

/// <summary>
/// Tests for <see cref="HistoryWindow"/>.
/// </summary>
public sealed class HistoryWindowTests
{
    private const long Hour = 3_600_000;

    [Theory]
    [InlineData(Hour, 1)]
    [InlineData(24 * Hour, 6)]
    [InlineData(30 * 24 * Hour, 32)]
    public void Cover_WholeRoundBucketsWithinTheBudget(long length, int metricCount)
    {
        const long From = 1_790_000_012_345;
        string[] metrics = [.. Enumerable.Range(0, metricCount).Select(static i => $"Process.Metric{i}")];
        HistoryWindow window = HistoryWindow.Cover(From, From + length, 1000, metrics, 600, 0);

        Assert.True(window.Start <= From && window.End >= From + length, "the range is covered");
        Assert.Equal(0, window.Start % window.StepMs);
        Assert.InRange(window.Points, 2, Math.Min(600, HistoryPayload.FitPoints(metricCount, HistoryPayload.NameBytes(metrics), HistoryPayload.DefaultBudget)));
    }

    [Fact]
    public void Cover_ShortRange_StillHasTwoBuckets()
        => Assert.Equal(2, HistoryWindow.Cover(60_000, 60_001, 60_000, ["Process.CpuPercent"], 600, 0).Points);
}
