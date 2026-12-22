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
    public void Detect_SteadyClimb_ReportsTheRatePerMinute()
    {
        DiagnosticFinding finding = Assert.Single(Find(new(), 200, static i => 1000 + (5.0 * i) + (i * 7 % 5)));
        Assert.Equal(FindingKind.Trend, finding.Kind);
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.Equal(300.0, finding.Score, 10.0);
        Assert.Equal(SeriesFixtures.At(199), finding.At);
        Assert.Equal(NoticeCode.Rising, finding.Message.Code);
    }

    [Fact]
    public void Detect_LeakUnderneathASawtooth_IsFound()
        => Assert.Single(Find(new(), 600, static i => 200 + (0.5 * i) + (i % 20 * 5)));

    [Fact]
    public void Detect_LeakAfterALongCalm_IsFound()
        => Assert.Single(Find(new(), 600, static i => 200 + (i > 350 ? i - 350 : 0)));

    [Fact]
    public void Detect_Sawtooth_IsNothing()
        => Assert.Empty(Find(new(), 600, static i => 200 + (i % 100 * 2)));

    [Fact]
    public void Detect_ClimbThatEnded_IsNothing()
        => Assert.Empty(Find(new(), 600, static i => 200 + Math.Min(i, 440)));

    [Fact]
    public void Detect_Fall_IsNothing() => Assert.Empty(Find(new(), 600, static i => 1000 - i));

    [Fact]
    public void Detect_LessThanThreeMinutes_IsTooEarly() => Assert.Empty(Find(new(), 170, static i => 1000 + (50.0 * i)));

    [Theory]
    [InlineData(0.1, 0)]
    [InlineData(0.6, 1)]
    [InlineData(3, 2)]
    public void Detect_GrowthDecides(double perSecond, int expected)
    {
        // Limits: at least 64, critical once doubled by 256.
        List<DiagnosticFinding> findings = Find(new(64, 0.25, 512, 256), 301, i => 200 + (perSecond * i));
        Assert.Equal(expected, findings.Count == 0 ? 0 : (int)findings[0].Severity);
    }

    private static List<DiagnosticFinding> Find(TrendDetector detector, int n, Func<int, double> value)
        => SeriesFixtures.Find((m, t, v, o) => detector.Detect(m, t, v, o), n, value);
}
