// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Alerts;
using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Domain.Tests.Alerts;

/// <summary>
/// Tests for IncidentTracker.
/// </summary>
public sealed class IncidentTrackerTests
{
    private const long Minute = 60_000;
    private const long Pass = 5000;

    private readonly IncidentTracker _tracker = new(TimeSpan.FromMinutes(10));

    [Fact]
    public void Observe_FirstCall_OnlyLearns()
    {
        Assert.Empty(Observe(Minute, Finding("A", Minute)));
        Assert.Empty(Observe(Minute + Pass, Finding("A", Minute + Pass)));
    }

    [Theory]
    [InlineData(FindingKind.Spike)]
    [InlineData(FindingKind.Trend)]
    [InlineData(FindingKind.Limit)]
    public void Observe_AProblemThatLasts_IsOneIncident_EvenWhenItsStartIsForgotten(FindingKind kind)
    {
        _ = Observe(Minute);
        List<long> told = [];
        for (int pass = 1; pass < 1000; pass++)
        {
            // Ten minutes of history are kept.
            long at = Minute + (pass * Pass);
            DiagnosticFinding finding = Finding("A", at) with { Kind = kind, Since = Math.Max(Minute, at - (10 * Minute)) };
            told.AddRange(Observe(at, finding).Select(static f => f.At));
        }

        Assert.Equal([Minute + Pass], told);
    }

    [Fact]
    public void Observe_WhatWasSeenBeforeTheLastAnalysis_IsNotNews()
    {
        _ = Observe(Minute);
        _ = Observe(2 * Minute, Finding("A", (2 * Minute) - 1000) with { Severity = FindingSeverity.Warning });

        // It looks worse once its baseline has left the history.
        Assert.Empty(Observe(3 * Minute, Finding("A", (2 * Minute) - 1000)));
    }

    [Theory]
    [InlineData(NoticeCode.WasAboveLimit)]
    [InlineData(NoticeCode.WasBelowLimit)]
    public void Observe_AnEndedBreach_IsNotNews_AndDoesNotStartTheCoolDown(NoticeCode ended)
    {
        _ = Observe(Minute);
        Assert.Empty(Observe(Minute + Pass, Finding("A", Minute + 1, ended)));
        Assert.Single(Observe(Minute + (2 * Pass), Finding("A", Minute + (2 * Pass))));
    }

    [Fact]
    public void Observe_AfterTheCoolDown_IsNewsAgain()
    {
        _ = Observe(Minute);
        Assert.Single(Observe(2 * Minute, Finding("A", 2 * Minute)));

        // Counted from the last one, told or not.
        Assert.Empty(Observe(11 * Minute, Finding("A", 11 * Minute)));
        Assert.Empty(Observe(20 * Minute, Finding("A", 20 * Minute)));
        Assert.Single(Observe(30 * Minute, Finding("A", 30 * Minute)));
    }

    [Fact]
    public void Observe_CountsEachMetricByItself_AndOnlyCriticalFindings()
    {
        _ = Observe(Minute);
        IReadOnlyList<DiagnosticFinding> news = Observe(
            Minute + Pass, Finding("A", Minute + Pass), Finding("A", Minute + 1), Finding("B", Minute + Pass),
            Finding("C", Minute + Pass) with { Severity = FindingSeverity.Warning });
        Assert.Equal(["A", "B"], news.Select(static f => f.Metric));
    }

    [Fact]
    public void Observe_WhatTheUserSaw_IsNotNewsLater()
    {
        _ = Observe(Minute);
        Assert.Empty(_tracker.Observe([Finding("A", Minute + Pass)], Minute + Pass, isSeen: true));
        Assert.Empty(Observe(Minute + (2 * Pass), Finding("A", Minute + (2 * Pass))));
    }

    [Fact]
    public void Reset_LearnsAgain()
    {
        _ = Observe(Minute);
        _tracker.Reset();
        Assert.Empty(Observe(Minute + Pass, Finding("A", Minute + Pass)));
    }

    private IReadOnlyList<DiagnosticFinding> Observe(long sampledAt, params DiagnosticFinding[] findings) => _tracker.Observe(findings, sampledAt);

    private static DiagnosticFinding Finding(string metric, long at, NoticeCode code = NoticeCode.StaysHigh)
        => new(FindingKind.Limit, FindingSeverity.Critical, metric, new Notice(code), 9, at);
}
