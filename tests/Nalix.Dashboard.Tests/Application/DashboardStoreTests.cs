// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.Tests.TestSupport;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Tests.Application;

/// <summary>
/// Tests for DashboardStore.
/// </summary>
public sealed class DashboardStoreTests
{
    [Test]
    public void Connect_SamplesBasicsAndRemembersTheKey()
    {
        FakeServer server = new();
        DashboardStore store = Connected(server);

        Check.Equal(ConnectionStatus.Connected, store.Status);
        Check.Equal(1L, store.SampleCount);
        Check.Equal(DashboardStore.BaseTargets, server.LastTargets);
        Check.Equal(FakeServer.Key, server.StoredKey);
        Check.True(store.GetSection(Sections.Process) is not null, "section kept");
    }

    [Test]
    public void Connect_MalformedKey_NeverReachesTheServer()
    {
        FakeServer server = new();
        DashboardStore store = new(server, server, server);
        Check.True(!store.ConnectAsync(new ServerEndpoint(), "nope", false).GetAwaiter().GetResult(), "rejected");
        Check.Equal(0, server.Connects);
        Check.Equal(ConnectionStatus.Faulted, store.Status);
        Check.True(store.Error is not null, "says why");
    }

    [Test]
    public void Watch_AddsTheSectionToTheNextSample()
    {
        FakeServer server = new();
        DashboardStore store = Connected(server);
        using IDisposable watch = store.Watch(RuntimeObservationTargets.TASKS);
        Check.Equal(DashboardStore.BaseTargets | RuntimeObservationTargets.TASKS, server.LastTargets);
    }

    [Test]
    public void Sample_OnlyAnnouncesSamples()
    {
        FakeServer server = new();
        DashboardStore store = Connected(server);
        StoreChange seen = StoreChange.None;
        store.Changed += change => seen |= change;
        using IDisposable watch = store.Watch(RuntimeObservationTargets.TASKS);
        Check.Equal(StoreChange.Samples, seen);
    }

    [Test]
    public void Disconnect_ForgetsTheKey()
    {
        FakeServer server = new();
        DashboardStore store = Connected(server);
        store.DisconnectAsync().GetAwaiter().GetResult();
        Check.Equal(ConnectionStatus.Disconnected, store.Status);
        Check.Equal(null, server.StoredKey);
    }

    private static DashboardStore Connected(FakeServer server)
    {
        DashboardStore store = new(server, server, server);
        Check.True(store.ConnectAsync(new ServerEndpoint(), FakeServer.Key, false).GetAwaiter().GetResult(), "connected");
        return store;
    }
}
