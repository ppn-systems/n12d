// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Tests.TestSupport;

namespace Nalix.Dashboard.Tests.Domain.Metrics;

/// <summary>
/// Tests for MetricSeries.
/// </summary>
public sealed class MetricSeriesTests
{
    [Test]
    public void CopiesAfterWrapping_StayInOrder()
    {
        MetricSeries series = new("m", 5);
        for (int i = 1; i <= 8; i++)
        {
            series.Add(i * 100, i);
        }

        Check.Equal("6,7,8", string.Join(',', series.Tail(3)));
        Check.Equal("4,5,6,7,8", string.Join(',', series.Tail(50)));
        (long[] times, double[] values) = series.Since(550);
        Check.Equal("600,700,800", string.Join(',', times));
        Check.Equal("6,7,8", string.Join(',', values));
        Check.Equal(0, series.Since(900).Times.Length);
        Check.Equal(5, series.Since(long.MinValue).Times.Length);

        long[] allTimes = new long[5];
        double[] allValues = new double[5];
        series.CopyTo(allTimes, allValues);
        Check.Equal("4,5,6,7,8", string.Join(',', allValues));
    }
}
