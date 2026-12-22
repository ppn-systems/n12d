// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.History;

namespace Nalix.Dashboard.Domain.Tests.History;

/// <summary>
/// Tests for HistoryRange.
/// </summary>
public sealed class HistoryRangeTests
{
    [Fact]
    public void Resolve_Relative_EndsNowAndIsTrimmedToFirstSample()
    {
        HistoryRange hour = HistoryRange.Ending(TimeSpan.FromHours(1));
        Assert.Null(hour.Resolve(10_000_000, null, out long from, out long to));
        Assert.Equal(6_400_000L, from);
        Assert.Equal(10_000_000L, to);
        Assert.Null(hour.Resolve(10_000_000, 9_000_000, out from, out _));
        Assert.Equal(9_000_000L, from);
    }

    [Fact]
    public void Resolve_Fixed_ExplainsWhatIsWrong()
    {
        Assert.True(HistoryRange.Between(1, null).Resolve(9, null, out _, out _) is not null, "missing end");
        Assert.True(HistoryRange.Between(5, 5).Resolve(9, null, out _, out _) is not null, "empty range");
        Assert.Null(HistoryRange.Between(1, 5).Resolve(9, 3, out long from, out _));
        Assert.Equal(1L, from);
    }

    [Fact]
    public void Summary_SkipsEmptyBucketsAndReportsTheRealPeak()
    {
        HistoryMetric metric = new("m", [1, double.NaN, 3], [2, double.NaN, 9]);
        HistorySummary summary = HistorySummary.Of([10, 20, 30], metric)!;
        Assert.Equal(new HistorySummary(1, 2, 9, 30), summary);
        Assert.Null(HistorySummary.Of([10], new HistoryMetric("m", [double.NaN], [double.NaN])));
    }
}
