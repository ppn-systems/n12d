// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Diagnostics;
using Nalix.Dashboard.Application.Tests.TestSupport;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Application.Tests.Diagnostics;

/// <summary>
/// Tests for HealthMonitor.
/// </summary>
public sealed class HealthMonitorTests : IAsyncDisposable
{
    private readonly FakeServer _server = new();
    private readonly DashboardStore _store;
    private readonly HealthMonitor _monitor;

    public HealthMonitorTests()
    {
        _store = new DashboardStore(_server, _server, _server);
        _monitor = new HealthMonitor(_store);
    }

    public ValueTask DisposeAsync() => _store.DisposeAsync();

    [Fact]
    public async Task Refresh_FollowsEverySampleUntilThereIsAVerdict_ThenAnalysesOnceForEveryoneWhoAsks()
    {
        await ConnectAsync();
        while (_store.SampleCount < HealthVerdict.MinimumSamples)
        {
            Sample();
            Assert.True(_monitor.Refresh(), "still collecting");
        }

        Assert.Equal(HealthLevel.Healthy, _monitor.Verdict.Level);
        long analyzedAt = _monitor.AnalyzedAt;
        Assert.False(_monitor.Refresh(), "someone else, same sample");
        Sample();
        Assert.False(_monitor.Refresh(), "too soon");
        Assert.Equal(analyzedAt, _monitor.AnalyzedAt);
        Assert.True(_monitor.Refresh(force: true), "asked for");

        // An analysis of a few samples costs next to nothing, but a busy test machine can stall it.
        _server.StepMs = 10_000_000;
        Sample();
        Assert.True(_monitor.Refresh(), "later");
        _store.ClearHistory();
        Assert.True(_monitor.Refresh(), "cleared");
    }

    [Fact]
    public async Task Refresh_FollowsTheLimits()
    {
        await ConnectAsync();
        for (int i = 0; i < 20; i++)
        {
            Sample();
        }

        _ = _monitor.Refresh();
        Assert.Empty(_monitor.Findings);
        await _store.SetRulesAsync([new("Process.UptimeMs", RuleDirection.Above, 1, HoldSeconds: 5)]);
        Assert.True(_monitor.Refresh(), "at once");
        Assert.Equal(FindingKind.Limit, Assert.Single(_monitor.Findings).Kind);
    }

    private async Task ConnectAsync()
    {
        await _store.InitializeAsync();
        Assert.True(await _store.ConnectAsync(new ServerEndpoint(), FakeServer.Key, false), "connected");
    }

    // Watching a section samples at once.
    private void Sample() => _store.Watch(RuntimeObservationTargets.TASKS).Dispose();
}
