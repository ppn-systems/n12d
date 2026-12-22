// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Alerts;
using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.TestKit;

namespace Nalix.Dashboard.Domain.Tests.Alerts;

/// <summary>
/// Tests for IncidentTracker.
/// </summary>
public sealed class IncidentTrackerTests
{
    private const long Minute = 60_000;
    private const long Pass = 5000;

    private readonly IncidentTracker _tracker = new(TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(2));
    private readonly MetricHistory _history = new(60);

    [Fact]
    public void Observe_FirstCall_OnlyLearns()
    {
        Assert.Empty(Observe(Minute, Limit("A", Minute)));
        Assert.Empty(Observe(Minute + Pass, Limit("A", Minute + Pass)));
        Assert.Empty(Observe(Minute + (2 * Pass), Limit("A", Minute + (2 * Pass))));
    }

    [Fact]
    public void Observe_AProblemThatLasts_IsOneIncident_ToldBySecondAnalysis()
    {
        _ = Observe(Minute);
        List<long> told = [];
        for (int pass = 1; pass < 1000; pass++)
        {
            long at = Minute + (pass * Pass);
            told.AddRange(Observe(at, Limit("A", at)).Select(static f => f.At));
        }

        Assert.Equal([Minute + (2 * Pass)], told);
    }

    [Fact]
    public void Observe_TheSameSamplesAgain_ConfirmNothing()
    {
        _ = Observe(Minute);
        Assert.Empty(Observe(Minute + Pass, Limit("A", Minute + Pass)));
        Assert.Empty(Observe(Minute + Pass, Limit("A", Minute + Pass)));
        Assert.Single(Observe(Minute + (2 * Pass), Limit("A", Minute + (2 * Pass))));
    }

    [Fact]
    public void Observe_AProblemOverByTheNextAnalysis_IsNotNews()
    {
        _ = Observe(Minute);
        Assert.Empty(Observe(Minute + Pass, Limit("A", Minute + Pass)));
        Assert.Empty(Observe(Minute + (2 * Pass), Limit("A", Minute + Pass, NoticeCode.WasAboveLimit)));

        // It does not start the cool-down either: the real one may follow.
        Assert.Empty(Observe(Minute + (3 * Pass), Limit("A", Minute + (3 * Pass))));
        Assert.Single(Observe(Minute + (4 * Pass), Limit("A", Minute + (4 * Pass))));
    }

    [Theory]
    [InlineData(NoticeCode.WasAboveLimit)]
    [InlineData(NoticeCode.WasBelowLimit)]
    public void Observe_AnEndedBreach_IsNeverNews(NoticeCode ended)
    {
        _ = Observe(Minute);
        for (int pass = 1; pass < 10; pass++)
        {
            Assert.Empty(Observe(Minute + (pass * Pass), Limit("A", Minute + 1, ended)));
        }
    }

    [Fact]
    public void Observe_AfterTheCoolDown_IsNewsAgain()
    {
        _ = Observe(Minute);
        _ = Observe(2 * Minute, Limit("A", 2 * Minute));
        Assert.Single(Observe(3 * Minute, Limit("A", 3 * Minute)));

        // Counted from the last one, told or not.
        Assert.Empty(Observe(12 * Minute, Limit("A", 12 * Minute)));
        Assert.Empty(Observe(21 * Minute, Limit("A", 21 * Minute)));
        Assert.Empty(Observe(31 * Minute, Limit("A", 31 * Minute)));
        Assert.Single(Observe(32 * Minute, Limit("A", 32 * Minute)));
    }

    [Fact]
    public void Observe_CountsEachMetricByItself_AndOnlyCriticalFindings()
    {
        _ = Observe(Minute);
        IReadOnlyList<DiagnosticFinding> news = [];
        for (long at = Minute + Pass; at <= Minute + (2 * Pass); at += Pass)
        {
            news = Observe(at, Limit("A", at), Limit("B", at), Limit("C", at) with { Severity = FindingSeverity.Warning });
        }

        Assert.Equal(["A", "B"], news.Select(static f => f.Metric).Order());
    }

    [Fact]
    public void Observe_AnOldFinding_IsNotNews()
    {
        _ = Observe(Minute);
        Assert.Empty(Observe(10 * Minute, Limit("A", 7 * Minute)));
        Assert.Empty(Observe(11 * Minute, Limit("A", 7 * Minute)));
    }

    [Fact]
    public void Observe_WhatTheUserSaw_IsNotNewsLater()
    {
        _ = Observe(Minute);
        _ = Observe(Minute + Pass, Limit("A", Minute + Pass));
        Assert.Empty(_tracker.Observe([Limit("A", Minute + (2 * Pass))], _history, Minute + (2 * Pass), isSeen: true));
        Assert.Empty(Observe(Minute + (3 * Pass), Limit("A", Minute + (3 * Pass))));
        Assert.Empty(Observe(Minute + (4 * Pass), Limit("A", Minute + (4 * Pass))));
    }

    [Theory]
    [InlineData(500, true)]
    [InlineData(10, false)]
    public void Observe_ASpike_IsNewsOnlyWhileItsLevelStays(double after, bool isNews)
    {
        for (int second = 0; second < 20; second++)
        {
            Record(second, 10);
        }

        _ = Observe(19_000);
        Record(20, 500);
        Record(21, after);
        DiagnosticFinding spike = Spike("Process.X", 20_000);
        Assert.Empty(Observe(21_000, spike));
        for (int second = 22; second < 27; second++)
        {
            Record(second, after);
        }

        // The analysis repeats the spike in both cases.
        Assert.Equal(isNews ? [spike] : [], Observe(26_000, spike));
        Assert.Empty(Observe(31_000, spike));
    }

    [Fact]
    public void Observe_ASpikeThatLooksWorseLater_IsNotNews()
    {
        for (int second = 0; second < 20; second++)
        {
            Record(second, second < 10 ? 10 : 500);
        }

        _ = Observe(9000);
        _ = Observe(14_000, Spike("Process.X", 10_000) with { Severity = FindingSeverity.Warning });
        Assert.Empty(Observe(19_000, Spike("Process.X", 10_000)));
        Assert.Empty(Observe(24_000, Spike("Process.X", 10_000)));
    }

    [Fact]
    public void Reset_LearnsAgain()
    {
        _ = Observe(Minute);
        _ = Observe(Minute + Pass, Limit("A", Minute + Pass));
        _tracker.Reset();
        Assert.Empty(Observe(Minute + (2 * Pass), Limit("A", Minute + (2 * Pass))));
        Assert.Empty(Observe(Minute + (3 * Pass), Limit("A", Minute + (3 * Pass))));
    }

    private IReadOnlyList<DiagnosticFinding> Observe(long sampledAt, params DiagnosticFinding[] findings) => _tracker.Observe(findings, _history, sampledAt);

    private void Record(int second, double value)
        => _history.Record(ReportFixtures.Snapshot(second * 1000, $$"""{ "Process": { "X": {{value}} } }"""));

    private static DiagnosticFinding Limit(string metric, long at, NoticeCode code = NoticeCode.AboveLimit)
        => new(FindingKind.Limit, FindingSeverity.Critical, metric, new Notice(code), 9, at);

    private static DiagnosticFinding Spike(string metric, long at)
        => new(FindingKind.Spike, FindingSeverity.Critical, metric, new Notice(NoticeCode.Spike), 9, at);
}
