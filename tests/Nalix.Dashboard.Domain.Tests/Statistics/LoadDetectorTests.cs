// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.Domain.Statistics;
using Nalix.Dashboard.Domain.Tests.TestSupport;

namespace Nalix.Dashboard.Domain.Tests.Statistics;

/// <summary>
/// Tests for <see cref="LoadDetector"/>.
/// </summary>
public sealed class LoadDetectorTests
{
    private static readonly LoadDetector s_cpu = new(80, 90);
    private static readonly LoadDetector s_latency = new(1000, 2000, 3);

    [Theory]
    [InlineData(95, 5, FindingSeverity.Info)]
    [InlineData(95, 22, FindingSeverity.Warning)]
    [InlineData(95, 32, FindingSeverity.Critical)]
    [InlineData(85, 200, FindingSeverity.Warning)]
    public void Detect_SeverityFollowsHeightAndDuration(double load, int seconds, FindingSeverity expected)
    {
        DiagnosticFinding finding = Assert.Single(Find(s_cpu, 60 + seconds, i => i >= 60 ? load : 5));
        Assert.Equal(expected, finding.Severity);
    }

    [Fact]
    public void Detect_LastingLoad_SaysHowHighHowLongAndWhatIsUsual()
    {
        // One dip in between does not end it, and it counts into the average.
        DiagnosticFinding finding = Assert.Single(Find(s_cpu, 200, static i => i is >= 100 and <= 160 && i != 130 ? 95 : 5));
        Assert.Equal(NoticeCode.StaysHigh, finding.Message.Code);
        Assert.Equal([new Quantity("Test.Metric", 94), new Quantity("DurationMs", 60_000), new Quantity("Test.Metric", 5)], finding.Message.Args);
        Assert.Equal(SeriesFixtures.At(100), finding.Since);
        Assert.Equal(SeriesFixtures.At(160), finding.At);
    }

    [Fact]
    public void Detect_ScatteredPeaks_AreOneInfo()
    {
        DiagnosticFinding finding = Assert.Single(Find(s_cpu, 600, static i => i % 40 == 39 ? 97 : 5));
        Assert.Equal(FindingSeverity.Info, finding.Severity);
    }

    [Fact]
    public void Detect_SlowSampling_StillNeedsSeveralSamples()
    {
        Assert.Equal(FindingSeverity.Info, Assert.Single(Find(s_cpu, 12, static i => i >= 8 ? 95 : 5, 30_000)).Severity);
        Assert.Equal(FindingSeverity.Critical, Assert.Single(Find(s_cpu, 14, static i => i >= 8 ? 95 : 5, 30_000)).Severity);
    }

    [Fact]
    public void Detect_LatencyFarAwayServer_IsNotTrouble()
    {
        // Slow, but no slower than ever.
        Assert.Empty(Find(s_latency, 300, static _ => 1300));
        Assert.Empty(Find(s_latency, 300, static i => i < 100 ? 900 : 1300));
        Assert.Equal(FindingSeverity.Warning, Assert.Single(Find(s_latency, 300, static _ => 2500)).Severity);
    }

    [Fact]
    public void Detect_LatencyJump_IsCritical()
        => Assert.Equal(FindingSeverity.Critical, Assert.Single(Find(s_latency, 100, static i => i < 60 ? 5 : 2000 + i)).Severity);

    [Fact]
    public void Detect_IncidentsFarApart_StaySeparate()
        => Assert.Equal(2, Find(s_cpu, 600, static i => i is (> 100 and < 160) or (> 400 and < 460) ? 95 : 5).Count);

    // The time between two bursts is neither load nor part of the average.
    [Fact]
    public void Detect_TwoBursts_AreOneFindingThatCountsOnlyTheBursts()
    {
        DiagnosticFinding finding = Assert.Single(Find(s_cpu, 520, static i => i is (>= 300 and < 340) or (>= 440 and < 480) ? 95 : 5));
        Assert.Equal(FindingSeverity.Critical, finding.Severity);
        Assert.Equal([new Quantity("Test.Metric", 95), new Quantity("DurationMs", 78_000), new Quantity("Test.Metric", 5)], finding.Message.Args);
        Assert.Equal((SeriesFixtures.At(300), SeriesFixtures.At(479)), (finding.Since, finding.At));
    }

    [Fact]
    public void Detect_LoadThatDipsOften_SaysTheAverageOfEverySample()
    {
        static double load(int i) => i % 5 == 4 ? 5 : 85;
        DiagnosticFinding finding = Assert.Single(Find(s_cpu, 300, load));

        int since = (int)((finding.Since - SeriesFixtures.Start) / 1000);
        int at = (int)((finding.At - SeriesFixtures.Start) / 1000);
        Assert.Equal(69, Math.Round(Enumerable.Range(since, at - since + 1).Average(load)));
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.Equal(new Quantity("Test.Metric", 69), finding.Message.Args[0]);
    }

    // The second burst has to last as long as a first one, however short the calm before it was.
    [Fact]
    public void Detect_ShortSecondBurst_DoesNotCountAsLasting()
    {
        DiagnosticFinding finding = Assert.Single(Find(s_cpu, 200, static i => i is (>= 0 and < 40) or (>= 100 and < 126) ? 95 : 5));
        Assert.Equal(FindingSeverity.Critical, finding.Severity);
        Assert.Equal(new Quantity("DurationMs", 39_000), finding.Message.Args[1]);
        Assert.Equal(SeriesFixtures.At(39), finding.At);
    }

    // Five samples are all that was seen of these two minutes.
    [Fact]
    public void Detect_PauseInSampling_IsNotLoad()
        => Assert.Empty(Find(s_cpu, [0, 1, 2, 3, 113], static _ => 95));

    [Fact]
    public void Detect_LoadOnBothSidesOfAPause_CountsWhatWasSeen()
    {
        DiagnosticFinding finding = Assert.Single(Find(s_cpu, [.. Enumerable.Range(0, 40), .. Enumerable.Range(99, 40)], static _ => 95));
        Assert.Equal(new Quantity("DurationMs", 78_000), finding.Message.Args[1]);
    }

    [Fact]
    public void Detect_SlowSampling_IsNotAPause()
    {
        DiagnosticFinding finding = Assert.Single(Find(s_cpu, 14, static i => i >= 8 ? 95 : 5, 30_000));
        Assert.Equal([new Quantity("Test.Metric", 95), new Quantity("DurationMs", 150_000), new Quantity("Test.Metric", 5)], finding.Message.Args);
    }

    private static List<DiagnosticFinding> Find(LoadDetector detector, int[] seconds, Func<int, double> value)
    {
        List<DiagnosticFinding> findings = [];
        detector.Detect("Test.Metric", [.. seconds.Select(SeriesFixtures.At)], [.. Enumerable.Range(0, seconds.Length).Select(value)], findings);
        return findings;
    }

    private static List<DiagnosticFinding> Find(LoadDetector detector, int n, Func<int, double> value, long stepMs = 1000)
        => SeriesFixtures.Find((m, t, v, o) => detector.Detect(m, t, v, o), n, value, stepMs: stepMs);
}
