// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Domain.Tests.Diagnostics;

/// <summary>
/// Tests for IncidentTracker.
/// </summary>
public sealed class IncidentTrackerTests
{
    private const long Minute = 60_000;

    private readonly IncidentTracker _tracker = new(TimeSpan.FromMinutes(10));

    [Fact]
    public void Observe_FirstCall_OnlyLearns()
    {
        Assert.Empty(_tracker.Observe([Finding("A", 1)], Minute));
        Assert.Empty(_tracker.Observe([Finding("A", 1)], 2 * Minute));
    }

    [Fact]
    public void Observe_ANewSpike_IsOneIncident()
    {
        _ = _tracker.Observe([], Minute);
        DiagnosticFinding spike = Finding("A", Minute + 1);
        Assert.Equal([spike], _tracker.Observe([spike], Minute + 5));
        Assert.Empty(_tracker.Observe([spike], Minute + 10));

        // The peak of the same run moves on, and further spikes follow within the cool-down.
        Assert.Empty(_tracker.Observe([Finding("A", Minute + 12), spike], Minute + 15));
        Assert.Empty(_tracker.Observe([Finding("A", 9 * Minute), spike], 9 * Minute));

        // Counted from the last one.
        Assert.Empty(_tracker.Observe([Finding("A", 18 * Minute)], 18 * Minute));
        Assert.Single(_tracker.Observe([Finding("A", 28 * Minute)], 28 * Minute));
    }

    [Fact]
    public void Observe_AProblemThatLasts_IsOneIncident()
    {
        _ = _tracker.Observe([], Minute);
        int incidents = 0;
        for (int minute = 2; minute < 120; minute++)
        {
            incidents += _tracker.Observe([Finding("A", minute * Minute, FindingKind.Trend)], minute * Minute).Count;
        }

        Assert.Equal(1, incidents);
    }

    [Fact]
    public void Observe_CountsEachMetricByItself_AndOnlyCriticalFindings()
    {
        _ = _tracker.Observe([], Minute);
        IReadOnlyList<DiagnosticFinding> news = _tracker.Observe(
            [Finding("A", Minute + 1), Finding("A", Minute + 2), Finding("B", Minute + 1), Finding("C", Minute + 1, severity: FindingSeverity.Warning)], Minute + 5);
        Assert.Equal(["A", "B"], news.Select(static f => f.Metric).Order());
        Assert.Equal(Minute + 2, news.Single(static f => f.Metric == "A").At);
    }

    [Fact]
    public void Observe_ASpikeThatLooksWorseLater_IsNotNews()
    {
        _ = _tracker.Observe([], Minute);
        _ = _tracker.Observe([Finding("A", Minute + 1, severity: FindingSeverity.Warning)], Minute + 5);
        Assert.Empty(_tracker.Observe([Finding("A", Minute + 1)], Minute + 10));

        // Another kind may well be dated back to when it began.
        Assert.Single(_tracker.Observe([Finding("A", Minute + 1, FindingKind.Trend)], Minute + 15));
    }

    [Fact]
    public void Reset_LearnsAgain()
    {
        _ = _tracker.Observe([], Minute);
        _tracker.Reset();
        Assert.Empty(_tracker.Observe([Finding("A", Minute + 1)], Minute + 5));
    }

    private static DiagnosticFinding Finding(string metric, long at, FindingKind kind = FindingKind.Spike, FindingSeverity severity = FindingSeverity.Critical)
        => new(kind, severity, metric, new Notice(NoticeCode.Raw, "x"), 9, at);
}
