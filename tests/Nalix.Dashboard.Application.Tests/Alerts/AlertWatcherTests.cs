// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Alerts;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Application.Settings;
using Nalix.Dashboard.Application.Tests.TestSupport;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Application.Tests.Alerts;

/// <summary>
/// Tests for AlertWatcher.
/// </summary>
public sealed class AlertWatcherTests : IAsyncDisposable
{
    private readonly FakeServer _server = new();
    private readonly FakeNotificationCenter _center = new();
    private readonly ManualTime _time = new();
    private readonly List<Alert> _alerts = [];
    private readonly DashboardStore _store;
    private readonly AlertWatcher _watcher;

    public AlertWatcherTests()
    {
        _store = new DashboardStore(_server, _server, _server);
        _watcher = new AlertWatcher(_store, _center, AlertPolicy.Default, _time);
        _watcher.Raised += _alerts.Add;
    }

    public async ValueTask DisposeAsync()
    {
        _watcher.Dispose();
        await _store.DisposeAsync();
    }

    [Fact]
    public async Task ASpike_WhileHidden_IsToldOnce()
    {
        await StartAsync();
        _center.Set(hidden: true);
        Sample(40);
        Assert.Empty(_alerts);
        Sample(6, pending: 5000);
        Sample(60);

        FindingsAlert alert = Assert.IsType<FindingsAlert>(Assert.Single(_alerts));
        Assert.Equal("Process.ThreadPoolPendingItems", Assert.Single(alert.Findings).Metric);
        Assert.False(alert.Silent, "calls attention");
    }

    [Fact]
    public async Task WhatHappensWhileVisible_IsNeverTold()
    {
        await StartAsync();
        Sample(40);
        Sample(6, pending: 5000);
        _center.Set(hidden: true);
        Sample(60);
        Assert.Empty(_alerts);
    }

    [Fact]
    public async Task RightAfterConnecting_NothingIsTold()
    {
        await StartAsync();
        _center.Set(hidden: true);
        Sample(20);
        Sample(5, pending: 5000);
        Sample(60);
        Assert.Empty(_alerts);
    }

    [Fact]
    public async Task ALimitBreachedSoonAfterConnecting_IsToldOnceItIsStillBreached()
    {
        await StartAsync();
        await _store.SetRulesAsync([new("Process.ThreadPoolPendingItems", RuleDirection.Above, 100, Severity: FindingSeverity.Critical)]);
        _center.Set(hidden: true);
        Sample(15);
        Sample(10, pending: 500);
        Assert.Empty(_alerts);
        Sample(900, pending: 500);
        Assert.Equal(FindingKind.Limit, Assert.Single(((FindingsAlert)Assert.Single(_alerts)).Findings).Kind);
    }

    [Fact]
    public async Task AfterAGap_TheJumpIsNotNews()
    {
        await StartAsync();
        _center.Set(hidden: true);
        Sample(40);
        _server.StepMs = 3_600_000;
        Sample(1, pending: 5000);
        _server.StepMs = 1000;
        Sample(60, pending: 5000);
        Assert.Empty(_alerts);
    }

    [Fact]
    public async Task FurtherMetrics_JoinTheSameNotificationWithoutASound()
    {
        await StartAsync();
        _center.Set(hidden: true);
        Sample(40);
        Sample(6, pending: 5000);
        Sample(6, pending: 5000, connections: 9000);
        Assert.Equal([1, 2], _alerts.Select(static a => ((FindingsAlert)a).Findings.Count));
        Assert.Equal([false, true], _alerts.Select(static a => a.Silent));

        // Once seen, the count starts over.
        _center.Set(hidden: false);
        _center.Set(hidden: true);
        Sample(6, pending: 5000, connections: 9000, bytes: 90_000_000);
        Assert.Equal("Connections.IngressBytesPerSecond", Assert.Single(((FindingsAlert)_alerts[^1]).Findings).Metric);
    }

    [Theory]
    [InlineData(false, NotificationAccess.Granted)]
    [InlineData(true, NotificationAccess.Blocked)]
    public async Task TurnedOffOrNotAllowed_NothingIsAnalysedOrTold(bool wanted, NotificationAccess access)
    {
        await StartAsync(wanted);
        _center.Set(hidden: true, access);
        long analyzedAt = _store.Health.AnalyzedAt;
        Sample(40);
        Sample(6, pending: 5000);
        Assert.Empty(_alerts);
        Assert.Equal(analyzedAt, _store.Health.AnalyzedAt);
    }

    [Fact]
    public async Task TurnedOnLater_OldFindingsAreNotNews()
    {
        await StartAsync(wanted: false);
        Sample(40);
        Sample(6, pending: 5000);
        await _store.UpdateSettingsAsync(_store.Settings with { Notifications = true });
        _center.Set(hidden: true);
        Sample(60);
        Assert.Empty(_alerts);
    }

    [Fact]
    public async Task ALostConnection_IsToldOnceItStaysLost_AndWhenItIsBack()
    {
        await StartAsync();
        _center.Set(hidden: true);
        _server.ConnectGate = new TaskCompletionSource();
        _server.Drop("gone");
        FailToReconnect(20);
        Assert.Empty(_alerts);
        FailToReconnect(15);
        FailToReconnect(60);
        ConnectionLostAlert lost = Assert.IsType<ConnectionLostAlert>(Assert.Single(_alerts));
        Assert.Equal(TimeSpan.FromSeconds(35), lost.Lasted);
        Assert.False(lost.Silent, "calls attention");

        ComeBack();
        ConnectionRestoredAlert back = Assert.IsType<ConnectionRestoredAlert>(_alerts[^1]);
        Assert.Equal(TimeSpan.FromSeconds(95), back.Lasted);

        // Down again right away: worth a line, not another sound.
        _server.ConnectGate = new TaskCompletionSource();
        _server.Drop("gone");
        FailToReconnect(35);
        Assert.True(_alerts[^1] is ConnectionLostAlert { Silent: true }, "silent");
        Assert.Equal(3, _alerts.Count);
    }

    [Fact]
    public async Task AShortInterruption_IsNotTold()
    {
        await StartAsync();
        _center.Set(hidden: true);
        _server.ConnectGate = new TaskCompletionSource();
        _server.Drop("gone");
        FailToReconnect(20);
        ComeBack();
        Sample(60);
        Assert.Empty(_alerts);
    }

    [Fact]
    public async Task ALossTheUserSaw_IsNotTold()
    {
        await StartAsync();
        _server.ConnectGate = new TaskCompletionSource();
        _server.Drop("gone");
        _time.Advance(TimeSpan.FromSeconds(40));
        _center.Set(hidden: true);
        FailToReconnect(60);
        Assert.Empty(_alerts);
    }

    [Fact]
    public async Task AnotherServer_StartsAfresh()
    {
        await StartAsync();
        _center.Set(hidden: true);
        Sample(40);
        Sample(6, pending: 5000);
        Assert.True(await _store.ConnectAsync(new ServerEndpoint { Host = "other" }, FakeServer.Key, false), "switched");
        Sample(20);
        Sample(5, pending: 5000);
        Assert.Single(_alerts);
        Sample(60);
        Sample(6, pending: 9000, connections: 9000);
        Assert.Equal("other", _alerts[^1].Server.Label);
        Assert.Equal(2, _alerts.Count);
    }

    [Fact]
    public async Task Disconnecting_IsNotALoss()
    {
        await StartAsync();
        _center.Set(hidden: true);
        await _store.DisconnectAsync();
        Assert.Empty(_alerts);
    }

    private async Task StartAsync(bool wanted = true)
    {
        _server.Settings = new DashboardSettings { IntervalMs = 10_000, Notifications = wanted };
        _server.Report = Report();
        await _store.InitializeAsync();
        Assert.True(await _store.ConnectAsync(new ServerEndpoint(), FakeServer.Key, false), "connected");
    }

    // Watching a section samples at once.
    private void Sample(int times, int pending = 0, int connections = 0, int bytes = 0)
    {
        _server.Report = Report(pending, connections, bytes);
        for (int i = 0; i < times; i++)
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            _store.Watch(RuntimeObservationTargets.TASKS).Dispose();
        }
    }

    // Time passes, then the running attempt to reconnect fails and the next one starts.
    private void FailToReconnect(int afterSeconds)
    {
        int connects = _server.Connects;
        Assert.True(SpinWait.SpinUntil(() => { _store.RetryNow(); return _store.Status == ConnectionStatus.Connecting; }, 5000), "trying");
        _time.Advance(TimeSpan.FromSeconds(afterSeconds));
        TaskCompletionSource attempt = _server.ConnectGate!;
        _server.ConnectGate = new TaskCompletionSource();
        attempt.SetException(new TimeoutException());
        connects = Math.Max(connects, _server.Connects);
        Assert.True(SpinWait.SpinUntil(() => { _store.RetryNow(); return _server.Connects > connects; }, 5000), "trying again");
    }

    private void ComeBack()
    {
        // The watcher subscribed first, so it has heard of the connection once this has.
        bool told = false;
        _store.Changed += change => told |= change == StoreChange.Connection && _store.Status == ConnectionStatus.Connected;
        _server.ConnectGate!.SetResult();
        _server.ConnectGate = null;
        Assert.True(SpinWait.SpinUntil(() => { _store.RetryNow(); return Volatile.Read(ref told); }, 5000), "back");
    }

    private static string Report(int pending = 0, int connections = 0, int bytes = 0)
        => $$"""{ "Process": { "ThreadPoolPendingItems": {{pending}} }, "Connections": { "TotalConnections": {{connections}}, "IngressBytesPerSecond": {{bytes}} } }""";
}
