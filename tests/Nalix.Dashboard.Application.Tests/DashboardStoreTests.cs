// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Tests.TestSupport;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Application.Tests;

/// <summary>
/// Tests for DashboardStore.
/// </summary>
public sealed class DashboardStoreTests
{
    [Fact]
    public async Task Connect_SamplesBasicsAndRemembersTheKey()
    {
        FakeServer server = new();
        DashboardStore store = await ConnectedAsync(server);

        Assert.Equal(ConnectionStatus.Connected, store.Status);
        Assert.Equal(1L, store.SampleCount);
        Assert.Equal(DashboardStore.BaseTargets, server.LastTargets);
        Assert.Equal(FakeServer.Key, Assert.Single(server.Keys).Value);
        Assert.NotNull(store.GetSection(Sections.Process));
    }

    [Fact]
    public async Task Connect_MalformedKey_NeverReachesTheServer()
    {
        FakeServer server = new();
        DashboardStore store = new(server, server, server);
        Assert.False(await store.ConnectAsync(new ServerEndpoint(), "nope", false), "rejected");
        Assert.Equal(0, server.Connects);
        Assert.Equal(ConnectionStatus.Faulted, store.Status);
        Assert.NotNull(store.Error);
    }

    [Fact]
    public async Task Watch_AddsTheSectionToTheNextSample()
    {
        FakeServer server = new();
        DashboardStore store = await ConnectedAsync(server);
        using IDisposable watch = store.Watch(RuntimeObservationTargets.TASKS);
        Assert.Equal(DashboardStore.BaseTargets | RuntimeObservationTargets.TASKS, server.LastTargets);
    }

    [Fact]
    public async Task Sample_OnlyAnnouncesSamples()
    {
        FakeServer server = new();
        DashboardStore store = await ConnectedAsync(server);
        StoreChange seen = StoreChange.None;
        store.Changed += change => seen |= change;
        using IDisposable watch = store.Watch(RuntimeObservationTargets.TASKS);
        Assert.Equal(StoreChange.Samples, seen);
    }

    [Fact]
    public async Task Disconnect_ForgetsTheKey()
    {
        FakeServer server = new();
        DashboardStore store = await ConnectedAsync(server);
        await store.DisconnectAsync();
        Assert.Equal(ConnectionStatus.Disconnected, store.Status);
        Assert.Empty(server.Keys);
    }

    [Fact]
    public async Task Rules_AreCleanedAndKeepTheirSectionsSampled()
    {
        FakeServer server = new();
        DashboardStore store = await ConnectedAsync(server);
        MetricRule tasks = new("Tasks.WorkersRunning", RuleDirection.Above, 5);
        MetricRule off = new("Buffers.RentCount", RuleDirection.Above, 5, Enabled: false);
        await store.SetRulesAsync([tasks, off, tasks, tasks with { Limit = double.NaN }]);
        Assert.Equal([tasks, off], store.Settings.Rules);

        // Any view that asks for a section triggers a sample; the rule's section comes along.
        using IDisposable watch = store.Watch(RuntimeObservationTargets.SESSIONS);
        Assert.Equal(DashboardStore.BaseTargets | RuntimeObservationTargets.SESSIONS | RuntimeObservationTargets.TASKS, server.LastTargets);
    }

    private static async Task<DashboardStore> ConnectedAsync(FakeServer server)
    {
        DashboardStore store = new(server, server, server);
        Assert.True(await store.ConnectAsync(new ServerEndpoint(), FakeServer.Key, false), "connected");
        return store;
    }
}
