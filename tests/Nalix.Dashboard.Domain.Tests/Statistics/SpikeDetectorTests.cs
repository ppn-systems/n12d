// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.Domain.Statistics;
using Nalix.Dashboard.Domain.Tests.TestSupport;

namespace Nalix.Dashboard.Domain.Tests.Statistics;

/// <summary>
/// Tests for <see cref="SpikeDetector"/>.
/// </summary>
public sealed class SpikeDetectorTests
{
    [Fact]
    public void Detect_InjectedSpikeInFlatSeries_ReturnsCriticalFinding()
    {
        const int n = 60;
        long[] times = SeriesFixtures.MakeTimes(n);
        double[] values = SeriesFixtures.MakeWobble(n);
        values[45] = 1000.0;

        List<DiagnosticFinding> findings = new();
        new SpikeDetector().Detect("Test.Metric", times, values, findings);

        Assert.Single(findings);
        Assert.Equal(FindingKind.Spike, findings[0].Kind);
        Assert.Equal(FindingSeverity.Critical, findings[0].Severity);
        Assert.Equal("Test.Metric", findings[0].Metric);
        Assert.Equal(times[45], findings[0].At);
        Assert.True(findings[0].Score >= 6.0, $"score {findings[0].Score} should be at least 2 x threshold");
        Assert.Equal(NoticeCode.Spike, findings[0].Message.Code);
        Assert.Equal(4, findings[0].Message.Args.Length);
    }

    [Fact]
    public void Detect_SmoothSeries_ReturnsNoFindings()
    {
        const int n = 120;
        long[] times = SeriesFixtures.MakeTimes(n);
        double[] values = new double[n];
        for (int i = 0; i < n; i++)
        {
            values[i] = 100.0 + 10.0 * Math.Sin(i / 20.0);
        }

        List<DiagnosticFinding> findings = new();
        new SpikeDetector().Detect("Test.Metric", times, values, findings);

        Assert.Empty(findings);
    }

    [Fact]
    public void Detect_ThreeSampleRun_ReturnsOneFinding()
    {
        const int n = 60;
        long[] times = SeriesFixtures.MakeTimes(n);
        double[] values = SeriesFixtures.MakeWobble(n);
        values[40] = 1000.0;
        values[41] = 1100.0;
        values[42] = 1050.0;

        List<DiagnosticFinding> findings = new();
        new SpikeDetector().Detect("Test.Metric", times, values, findings);

        // One finding for the run. The first spike sample is the strongest: the windows of samples 41 and 42
        // already contain the earlier spike, which inflates their baseline spread.
        Assert.Single(findings);
        Assert.Equal(times[40], findings[0].At);
        Assert.Equal(FindingSeverity.Critical, findings[0].Severity);
    }

    [Fact]
    public void Detect_SeparatedSpikes_ReturnsOneFindingEach()
    {
        const int n = 80;
        long[] times = SeriesFixtures.MakeTimes(n);
        double[] values = SeriesFixtures.MakeWobble(n);
        values[30] = 1000.0;
        values[60] = 1000.0;

        List<DiagnosticFinding> findings = new();
        new SpikeDetector().Detect("Test.Metric", times, values, findings);

        Assert.Equal(2, findings.Count);
        Assert.Equal(times[30], findings[0].At);
        Assert.Equal(times[60], findings[1].At);
    }

    [Fact]
    public void Detect_ManySpikes_ReturnsTwentyMostRecent()
    {
        // 25 spikes spaced 40 samples apart: each baseline is clean, so all 25 are candidates.
        const int n = 1000;
        long[] times = SeriesFixtures.MakeTimes(n);
        double[] values = SeriesFixtures.MakeWobble(n);
        for (int k = 0; k < 25; k++)
        {
            values[20 + 40 * k] = 1000.0;
        }

        List<DiagnosticFinding> findings = new();
        new SpikeDetector().Detect("Test.Metric", times, values, findings);

        Assert.Equal(20, findings.Count);
        Assert.Equal(times[20 + 40 * 5], findings[0].At);
        Assert.Equal(times[20 + 40 * 24], findings[19].At);
    }

    [Fact]
    public void Detect_NaNSample_SkipsNaNAndReturnsSpike()
    {
        const int n = 60;
        long[] times = SeriesFixtures.MakeTimes(n);
        double[] values = SeriesFixtures.MakeWobble(n);
        values[45] = double.NaN;
        values[46] = 1000.0;

        List<DiagnosticFinding> findings = new();
        new SpikeDetector().Detect("Test.Metric", times, values, findings);

        Assert.Single(findings);
        Assert.Equal(times[46], findings[0].At);
    }

    [Fact]
    public void Detect_TinyMoveFromAFlatBaseline_IsNotASpike()
    {
        // One queued item after a minute of none, and 0.89 % after a steady 0.88 %, are noise.
        foreach ((double level, double sample) in new[] { (0d, 1d), (0.88, 0.89), (1000d, 1100d) })
        {
            double[] values = new double[60];
            Array.Fill(values, level);
            values[45] = sample;
            List<DiagnosticFinding> findings = [];
            new SpikeDetector().Detect("Test.Metric", SeriesFixtures.MakeTimes(60), values, findings);
            Assert.Empty(findings);
        }
    }

    [Theory]
    [InlineData("Dashboard.RoundTripMs", 3, 12, 0)]
    [InlineData("Dashboard.RoundTripMs", 3, 80, 1)]
    [InlineData("Process.CpuPercent", 6, 15, 0)]
    [InlineData("Process.CpuPercent", 6, 90, 1)]
    [InlineData("Connections.TotalConnections", 100, 130, 0)]
    [InlineData("Connections.TotalConnections", 100, 20, 1)]
    public void Detect_CalmSeries_ReportsOnlyChangesThatMatter(string metric, double level, double value, int expected)
    {
        const int n = 40;
        double[] values = new double[n];
        Array.Fill(values, level);
        values[^1] = value;

        List<DiagnosticFinding> findings = new();
        new SpikeDetector().Detect(metric, SeriesFixtures.MakeTimes(n), values, findings);

        Assert.Equal(expected, findings.Count);
    }
}
