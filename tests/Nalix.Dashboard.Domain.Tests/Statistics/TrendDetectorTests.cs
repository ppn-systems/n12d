// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.Domain.Statistics;
using Nalix.Dashboard.Domain.Tests.TestSupport;

namespace Nalix.Dashboard.Domain.Tests.Statistics;

/// <summary>
/// Tests for <see cref="TrendDetector"/>.
/// </summary>
public sealed class TrendDetectorTests
{
    [Fact]
    public void Detect_SteadyRise_ReturnsRisingTrendFinding()
    {
        const int n = 180;
        long[] times = SeriesFixtures.MakeTimes(n);
        double[] values = new double[n];
        for (int i = 0; i < n; i++)
        {
            values[i] = 1000.0 + 5.0 * i + SeriesFixtures.Wobble(i);
        }

        List<DiagnosticFinding> findings = new();
        new TrendDetector().Detect("Test.Metric", times, values, findings);

        Assert.Single(findings);
        Assert.Equal(FindingKind.Trend, findings[0].Kind);
        Assert.Equal(300.0, findings[0].Score, 5.0);
        Assert.Equal(times[n - 1], findings[0].At);
        Assert.Equal(NoticeCode.Rising, findings[0].Message.Code);
        Assert.Equal(4, findings[0].Message.Args.Length);
    }

    [Fact]
    public void Detect_FlatNoisySeries_ReturnsNoFindings()
    {
        const int n = 180;
        long[] times = SeriesFixtures.MakeTimes(n);
        double[] values = new double[n];
        for (int i = 0; i < n; i++)
        {
            values[i] = 1000.0 + ((i * 37) % 11 - 5) * 3.0;
        }

        List<DiagnosticFinding> findings = new();
        new TrendDetector().Detect("Test.Metric", times, values, findings);

        Assert.Empty(findings);
    }

    [Fact]
    public void Detect_NaNPairs_IgnoresThemAndReturnsTrend()
    {
        const int n = 180;
        long[] times = SeriesFixtures.MakeTimes(n);
        double[] values = new double[n];
        for (int i = 0; i < n; i++)
        {
            values[i] = 1000.0 + 5.0 * i + SeriesFixtures.Wobble(i);
        }

        values[10] = double.NaN;
        values[30] = double.NaN;

        List<DiagnosticFinding> findings = new();
        new TrendDetector().Detect("Test.Metric", times, values, findings);

        Assert.Single(findings);
        Assert.Equal(times[n - 1], findings[0].At);
    }

    [Fact]
    public void Detect_RiseOfLessThanTwoMinutes_ReturnsNoFindings()
    {
        const int n = 100;
        double[] values = new double[n];
        for (int i = 0; i < n; i++)
        {
            values[i] = 1000.0 + 5.0 * i;
        }

        List<DiagnosticFinding> findings = new();
        new TrendDetector().Detect("Test.Metric", SeriesFixtures.MakeTimes(n), values, findings);

        Assert.Empty(findings);
    }

    [Fact]
    public void Detect_TooFewSamples_ReturnsNoFindings()
    {
        const int n = 10;
        long[] times = SeriesFixtures.MakeTimes(n);
        double[] values = new double[n];
        for (int i = 0; i < n; i++)
        {
            values[i] = 1000.0 + 50.0 * i;
        }

        List<DiagnosticFinding> findings = new();
        new TrendDetector().Detect("Test.Metric", times, values, findings);

        Assert.Empty(findings);
    }
}
