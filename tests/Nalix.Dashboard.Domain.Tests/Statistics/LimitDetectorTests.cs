// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.Domain.Statistics;
using Nalix.Dashboard.TestKit;

namespace Nalix.Dashboard.Domain.Tests.Statistics;

/// <summary>
/// Tests for LimitDetector. Samples are one second apart unless a test says otherwise, and the limit is 80 for 5 s.
/// </summary>
public sealed class LimitDetectorTests
{
    private const string Metric = "Process.GcPauseTimePercent";
    private const double Missing = double.NaN;

    private static readonly MetricRule s_rule = new(Metric, RuleDirection.Above, 80, HoldSeconds: 5);

    [Fact]
    public void Detect_HeldLongEnough_IsOneCurrentFinding()
    {
        DiagnosticFinding? finding = Detect(s_rule, [10, .. Repeat(90, 5), 95, 91]);

        Assert.NotNull(finding);
        Assert.Equal((FindingKind.Limit, FindingSeverity.Warning, Metric), (finding.Kind, finding.Severity, finding.Metric));
        Assert.Equal(NoticeCode.AboveLimit, finding.Message.Code);
        Assert.Equal([new Quantity(Metric, 91), new Quantity(Metric, 80), new Quantity("DurationMs", 6000)], finding.Message.Args);
        Assert.Equal(15, finding.Score);
        Assert.Equal(8000, finding.At);
    }

    [Fact]
    public void Detect_ContinuingBreach_KeepsOneFindingThatStaysCurrent()
    {
        for (int seconds = 6; seconds <= 300; seconds += 49)
        {
            DiagnosticFinding? finding = Detect(s_rule, Repeat(90, seconds));
            Assert.Equal((NoticeCode.AboveLimit, seconds * 1000L), (finding?.Message.Code, finding?.At));
        }
    }

    [Fact]
    public void Detect_ShorterThanTheHold_IsNothing()
        => Assert.Null(Detect(s_rule, [10, .. Repeat(90, 5), 10, 10, 10]));

    // Starting is strict: a limit "for 5 s" is not met by a value that keeps coming back.
    [Fact]
    public void Detect_DipBeforeTheHoldIsMet_StartsOver()
        => Assert.Null(Detect(s_rule, [90, 90, 90, 90, 10, 90, 90, 90, 90]));

    [Fact]
    public void Detect_NoHold_StillNeedsTwoSamples()
    {
        MetricRule rule = s_rule with { HoldSeconds = 0 };
        Assert.Null(Detect(rule, [10, 90, 10]));
        Assert.NotNull(Detect(rule, [10, 90, 90]));
    }

    // Ending is lenient: one or two samples within the limit are noise, and splitting a breach there would turn a value
    // that hovers around the limit into a stream of findings. Three in a row are a recovery.
    [Fact]
    public void Detect_UpToTwoCalmSamples_DoNotEndTheBreach()
    {
        DiagnosticFinding? hovering = Detect(s_rule, [.. Repeat(90, 6), 70, 70, 90, 70, 90, 70, 70]);
        Assert.Equal(NoticeCode.AboveLimitOnAndOff, hovering?.Message.Code);
        Assert.Equal([new Quantity(Metric, 90), new Quantity(Metric, 80), new Quantity("DurationMs", 12_000)], hovering?.Message.Args);

        DiagnosticFinding? recovered = Detect(s_rule, [.. Repeat(90, 5), 97, 70, 70, 70]);
        Assert.Equal(NoticeCode.WasAboveLimit, recovered?.Message.Code);
        Assert.Equal(new Quantity(Metric, 97), recovered?.Message.Args[0]);
        Assert.Equal(6000, recovered?.At);
    }

    // Each sentence, above a limit of 80 and, mirrored, below it.
    [Theory]
    [InlineData(new double[] { 90, 90, 90, 90, 90, 97, 91 }, NoticeCode.AboveLimit, NoticeCode.BelowLimit, 91, 6000)]
    [InlineData(new double[] { 90, 90, 90, 90, 90, 97, 70, 91 }, NoticeCode.AboveLimitOnAndOff, NoticeCode.BelowLimitOnAndOff, 97, 7000)]
    [InlineData(new double[] { 90, 90, 90, 90, 90, 97, 91, 70 }, NoticeCode.AboveLimitOnAndOff, NoticeCode.BelowLimitOnAndOff, 97, 7000)]
    [InlineData(new double[] { 90, 90, 90, 90, 90, 97, 91, 70, 70 }, NoticeCode.AboveLimitOnAndOff, NoticeCode.BelowLimitOnAndOff, 97, 8000)]
    [InlineData(new double[] { 90, 90, 90, 90, 90, 97, 70, 70, 70 }, NoticeCode.WasAboveLimit, NoticeCode.WasBelowLimit, 97, 5000)]
    [InlineData(new double[] { 90, 90, 90, 90, 90, 97, 70, 91, 70, 70, 70 }, NoticeCode.WasAboveLimitOnAndOff, NoticeCode.WasBelowLimitOnAndOff, 97, 7000)]
    public void Detect_SaysWhetherTheBreachWasUnbroken(double[] values, NoticeCode above, NoticeCode below, double value, int durationMs)
    {
        Check(s_rule, values, above, value);
        Check(s_rule with { Direction = RuleDirection.Below }, [.. values.Select(static v => 160 - v)], below, 160 - value);

        void Check(MetricRule rule, double[] samples, NoticeCode code, double told)
        {
            DiagnosticFinding? finding = Detect(rule, samples);
            Assert.Equal(code, finding?.Message.Code);
            Assert.Equal([new Quantity(Metric, told), new Quantity(Metric, 80), new Quantity("DurationMs", durationMs)], finding?.Message.Args);
            Assert.Equal(code >= NoticeCode.WasAboveLimit && code is not (NoticeCode.AboveLimitOnAndOff or NoticeCode.BelowLimitOnAndOff), finding?.HasEnded);
        }
    }

    [Fact]
    public void Detect_EndedBreach_AgesOut()
    {
        int remembered = (int)(LimitDetector.RememberMs / 1000);
        Assert.NotNull(Detect(s_rule, [.. Repeat(90, 6), .. Repeat(10, remembered)]));
        Assert.Null(Detect(s_rule, [.. Repeat(90, 6), .. Repeat(10, remembered + 1)]));
    }

    [Fact]
    public void Detect_SeveralBreaches_ReportsTheCurrentOneOnly()
    {
        DiagnosticFinding? finding = Detect(s_rule, [.. Repeat(99, 8), .. Repeat(10, 5), .. Repeat(90, 7)]);
        Assert.Equal(NoticeCode.AboveLimit, finding?.Message.Code);
        Assert.Equal(new Quantity("DurationMs", 6000), finding?.Message.Args[2]);

        // Until the second one has held, the first is still the last thing that happened.
        Assert.Equal(NoticeCode.WasAboveLimit, Detect(s_rule, [.. Repeat(99, 8), .. Repeat(10, 5), 90, 90])?.Message.Code);
    }

    [Fact]
    public void Detect_MissingValues_NeitherTripNorEndARule()
    {
        Assert.Null(Detect(s_rule, Repeat(Missing, 30)));
        Assert.Null(Detect(s_rule with { Direction = RuleDirection.Below }, Repeat(Missing, 30)));
        Assert.Null(Detect(s_rule, [90, .. Repeat(Missing, 8), 10]));
        Assert.Null(Detect(s_rule, [90, .. Repeat(double.PositiveInfinity, 8)]));
        Assert.Equal(NoticeCode.AboveLimit, Detect(s_rule, [90, 90, 90, Missing, Missing, 90, 90, Missing])?.Message.Code);
    }

    [Fact]
    public void Detect_MetricThatStoppedArriving_IsNotCurrent()
        => Assert.Equal(NoticeCode.WasAboveLimit, Detect(s_rule, [.. Repeat(90, 8), .. Repeat(Missing, 20)])?.Message.Code);

    [Fact]
    public void Detect_UnknownMetricOrRuleOff_IsNothing()
    {
        Assert.Null(Detect(s_rule with { Metric = "Process.Nope" }, Repeat(90, 10)));
        Assert.Null(Detect(s_rule with { Enabled = false }, Repeat(90, 10)));
    }

    // Two samples on either side of a pause say nothing about the time between them, be it minutes or seconds.
    [Theory]
    [InlineData(1000, 2000, 120_000, 121_000)]
    [InlineData(1000, 2000, 9000, 10_000)]
    [InlineData(1000, 9000, 10_000, 11_000)]
    public void Detect_PauseInSampling_DoesNotCountAsHeld(long a, long b, long c, long d) => Assert.Null(Detect(s_rule, At(a, b, c, d)));

    // Opening a view samples at once, between two regular samples.
    [Fact]
    public void Detect_ExtraSample_IsNotFollowedByAPause()
        => Assert.Equal(new Quantity("DurationMs", 20_000), Detect(s_rule, At(5000, 10_000, 15_000, 15_300, 20_000, 25_000))?.Message.Args[2]);

    [Fact]
    public void Detect_SlowSampling_IsNotAPause()
    {
        MetricHistory history = new(100);
        for (int i = 1; i <= 5; i++)
        {
            Record(history, i * 60_000, 90);
        }

        Assert.Equal(NoticeCode.AboveLimit, Detect(s_rule with { HoldSeconds = 60 }, history)?.Message.Code);
    }

    [Fact]
    public void Detect_HoldLongerThanTheKeptHistory_ReportsABreachThatFillsIt()
    {
        MetricRule rule = s_rule with { HoldSeconds = 600 };
        MetricHistory history = new(60);
        for (int i = 1; i <= 59; i++)
        {
            Record(history, i * 1000, 90);
        }

        Assert.Null(Detect(rule, history));
        Record(history, 60_000, 90);
        Assert.Equal(NoticeCode.AboveLimit, Detect(rule, history)?.Message.Code);
    }

    [Fact]
    public void Detect_Below_ReportsTheLowestValue()
    {
        MetricRule rule = s_rule with { Direction = RuleDirection.Below, Severity = FindingSeverity.Critical };
        Assert.Null(Detect(rule, Repeat(80, 10)));
        Assert.Equal(NoticeCode.BelowLimit, Detect(rule, Repeat(79, 10))?.Message.Code);

        DiagnosticFinding? ended = Detect(rule, [.. Repeat(50, 6), 20, 90, 90, 90]);
        Assert.Equal((NoticeCode.WasBelowLimit, FindingSeverity.Critical, 60d), (ended?.Message.Code, ended?.Severity, ended?.Score));
        Assert.Equal(new Quantity(Metric, 20), ended?.Message.Args[0]);
    }

    [Fact]
    public void Analyzer_IncludesTheLimits_WorstFirst()
    {
        MetricHistory history = Fill(Repeat(90, 40));
        MetricRule critical = s_rule with { Limit = 85, Severity = FindingSeverity.Critical };
        List<DiagnosticFinding> findings = new DiagnosticsAnalyzer().Analyze(history, [s_rule, critical]);

        Assert.Equal([FindingSeverity.Critical, FindingSeverity.Warning], findings.Select(static f => f.Severity));
        Assert.Equal(new HealthVerdict(HealthLevel.Critical, 1), HealthVerdict.From(findings, 40));
        Assert.DoesNotContain(new DiagnosticsAnalyzer().Analyze(history, []), static f => f.Kind == FindingKind.Limit);
    }

    private static double[] Repeat(double value, int count) => [.. Enumerable.Repeat(value, count)];

    private static DiagnosticFinding? Detect(MetricRule rule, double[] values) => Detect(rule, Fill(values));

    private static DiagnosticFinding? Detect(MetricRule rule, MetricHistory history)
    {
        List<DiagnosticFinding> findings = [];
        new LimitDetector().Detect(rule, history, findings);
        return findings.SingleOrDefault();
    }

    private static MetricHistory At(params long[] times)
    {
        MetricHistory history = new(100);
        foreach (long time in times)
        {
            Record(history, time, 90);
        }

        return history;
    }

    private static MetricHistory Fill(double[] values)
    {
        MetricHistory history = new(1000);
        for (int i = 0; i < values.Length; i++)
        {
            Record(history, (i + 1) * 1000, values[i]);
        }

        return history;
    }

    // NaN is not JSON: a missing value is a report without the field. Infinity is written as a number too large for a double.
    private static void Record(MetricHistory history, long time, double value)
    {
        string json = double.IsNaN(value) ? "{}" : double.IsInfinity(value) ? """{"GcPauseTimePercent":1e999}""" : $$"""{"GcPauseTimePercent":{{value}}}""";
        history.Record(ReportFixtures.Snapshot(time, $$"""{"Process":{{json}}}"""));
    }
}
