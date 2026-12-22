// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.History;
using Nalix.Dashboard.Tests.TestSupport;

namespace Nalix.Dashboard.Tests.Domain.History;

/// <summary>
/// Tests for HistoryRange.
/// </summary>
public sealed class HistoryRangeTests
{
    [Test]
    public void Resolve_Relative_EndsNowAndIsTrimmedToFirstSample()
    {
        HistoryRange hour = HistoryRange.Ending(TimeSpan.FromHours(1));
        Check.Equal(null, hour.Resolve(10_000_000, null, out long from, out long to));
        Check.Equal(6_400_000L, from);
        Check.Equal(10_000_000L, to);
        Check.Equal(null, hour.Resolve(10_000_000, 9_000_000, out from, out _));
        Check.Equal(9_000_000L, from);
    }

    [Test]
    public void Resolve_Fixed_ExplainsWhatIsWrong()
    {
        Check.True(HistoryRange.Between(1, null).Resolve(9, null, out _, out _) is not null, "missing end");
        Check.True(HistoryRange.Between(5, 5).Resolve(9, null, out _, out _) is not null, "empty range");
        Check.Equal(null, HistoryRange.Between(1, 5).Resolve(9, 3, out long from, out _));
        Check.Equal(1L, from);
    }

    [Test]
    public void Summary_SkipsEmptyBucketsAndReportsTheRealPeak()
    {
        HistoryMetric metric = new("m", [1, double.NaN, 3], [2, double.NaN, 9]);
        HistorySummary summary = HistorySummary.Of([10, 20, 30], metric)!;
        Check.Equal(new HistorySummary(1, 2, 9, 30), summary);
        Check.Equal(null, HistorySummary.Of([10], new HistoryMetric("m", [double.NaN], [double.NaN])));
    }
}
