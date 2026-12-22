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
    public void Detect_Burst_IsInfoWithTheUsualValue()
    {
        DiagnosticFinding finding = Assert.Single(Find(new(), 60, static i => i == 45 ? 1000 : 100));
        Assert.Equal(FindingSeverity.Info, finding.Severity);
        Assert.Equal(SeriesFixtures.At(45), finding.At);
        Assert.Equal(new Notice(NoticeCode.Spike).Code, finding.Message.Code);
        Assert.Equal([new Quantity("Test.Metric", 1000), new Quantity("Test.Metric", 100)], finding.Message.Args);
    }

    [Fact]
    public void Detect_BurstsEveryFewSeconds_AreTheBaseline()
        => Assert.Empty(Find(new(), 600, static i => i % 5 == 0 ? 100 + (i * 7 % 90) : 1));

    [Fact]
    public void Detect_Repeats_AreOneFindingWithTheirNumberAndPeak()
    {
        DiagnosticFinding finding = Assert.Single(Find(new(), 200, static i => i switch { 40 => 1000, 80 or 81 => 3000, 120 => 2000, _ => 100 }));
        Assert.Equal(3000, finding.Score, 0);
        Assert.Equal(new Notice(NoticeCode.Spikes).Code, finding.Message.Code);
        Assert.Equal(3, finding.Message.Args[2]);
        Assert.Equal(SeriesFixtures.At(120), finding.At);
        Assert.Equal(SeriesFixtures.At(40), finding.Since);
    }

    [Fact]
    public void Detect_FallsOnlyWhenAsked()
    {
        Assert.Empty(Find(new(), 60, static i => i > 40 ? 1 : 100));
        DiagnosticFinding finding = Assert.Single(Find(new(minRise: 20, factor: 2, falls: true), 60, static i => i > 40 ? 20 : 100));
        Assert.Equal(NoticeCode.Fell, finding.Message.Code);
        Assert.Equal(FindingSeverity.Info, finding.Severity);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(0.88, 0.89)]
    [InlineData(3, 7)]
    [InlineData(1000, 1100)]
    public void Detect_SmallMove_IsNothing(double level, double value) => Assert.Empty(Find(new(), 60, i => i == 45 ? value : level));

    [Fact]
    public void Detect_NaN_IsSkipped() => Assert.Single(Find(new(), 60, static i => i switch { 45 => double.NaN, 46 => 1000, _ => 100 }));

    private static List<DiagnosticFinding> Find(SpikeDetector detector, int n, Func<int, double> value)
        => SeriesFixtures.Find((m, t, v, o) => detector.Detect(m, t, v, o), n, value);
}
