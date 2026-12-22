// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Settings;
using Nalix.Dashboard.Application.Tests.TestSupport;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Application.Tests;

/// <summary>
/// Tests for DashboardStore with several saved servers.
/// </summary>
public sealed class SeveralServersTests
{
    private static readonly ServerEndpoint s_a = new() { Host = "a.example" };
    private static readonly ServerEndpoint s_b = new() { Host = "b.example" };
    private static readonly string s_keyB = new('b', AccessKey.HexLength);

    [Fact]
    public async Task Connect_SavesAServerOnceItAccepted()
    {
        FakeServer server = new() { ConnectGate = new TaskCompletionSource() };
        DashboardStore store = new(server, server, server);
        Task<bool> connecting = store.ConnectAsync(s_a, FakeServer.Key, true, "  Main  ");
        Assert.Empty(server.Servers.Items);
        server.ConnectGate.SetException(new InvalidOperationException("no"));
        Assert.False(await connecting, "refused");
        Assert.Empty(server.Servers.Items);
        Assert.Empty(server.Keys);

        server.ConnectGate = null;
        Assert.True(await store.ConnectAsync(s_a, FakeServer.Key, true, "  Main  "), "connected");
        SavedServer saved = Assert.Single(store.Servers);
        Assert.Equal("Main", saved.Label);
        Assert.True(saved.RememberKey, "remembers");
        Assert.Equal(saved.Id, server.Servers.CurrentId);
        Assert.True(store.HasKey(saved), "key known");
    }

    [Fact]
    public async Task Connect_ToASavedAddress_KeepsItsNameAndAddsNothing()
    {
        FakeServer server = new();
        DashboardStore store = await WithTwoAsync(server);
        await store.RenameServerAsync(store.Servers[0].Id, "First");
        Assert.True(await store.ConnectAsync(s_a with { Host = "A.EXAMPLE" }, s_keyB, false), "connected");
        Assert.Equal(2, store.Servers.Count);
        Assert.Equal("First", store.Server?.Label);
        Assert.Equal(s_keyB, server.Keys[store.Servers[0].Id]);
    }

    [Fact]
    public async Task Switch_ConnectsWithTheStoredKeyAndDropsTheOldSamples()
    {
        FakeServer server = new();
        DashboardStore store = await WithTwoAsync(server);
        Assert.NotNull(store.GetSection(Sections.Process));

        server.ConnectGate = new TaskCompletionSource();
        Task<bool> switching = store.SwitchAsync(store.Servers[0].Id);
        Assert.Equal("a.example", store.Server?.Label);
        Assert.True(store.IsSwitching, "switching");
        Assert.Null(store.Latest);
        Assert.Null(store.GetSection(Sections.Process));
        Assert.Empty(store.History.Series);
        Assert.Equal(0L, store.SampleCount);

        server.ConnectGate.SetResult();
        Assert.True(await switching, "switched");
        Assert.False(store.IsSwitching, "done");
        Assert.Equal(s_a, server.ConnectedTo);
        Assert.Equal(1L, store.SampleCount);
        Assert.Equal(store.Servers[0].Id, server.Servers.CurrentId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("late failure")]
    public async Task Switch_IgnoresAnAnswerOfTheServerLeft(string? error)
    {
        FakeServer server = new();
        DashboardStore store = await WithTwoAsync(server);
        TaskCompletionSource late = new();
        server.SampleGate = late;
        using IDisposable watch = store.Watch(RuntimeObservationTargets.TASKS);
        server.SampleGate = null;

        Assert.True(await store.SwitchAsync(store.Servers[0].Id), "switched");
        ObservationSnapshot? latest = store.Latest;
        server.SampleError = error;
        late.SetResult();
        await Task.Yield();
        Assert.Same(latest, store.Latest);
        Assert.Equal(1L, store.SampleCount);
        Assert.Null(store.Error);
    }

    [Fact]
    public async Task Switch_KeepsTheLimitsButStartsTheirHoldAgain()
    {
        FakeServer server = new();
        DashboardStore store = await WithTwoAsync(server);
        await store.SetRulesAsync([new MetricRule("Process.UptimeMs", RuleDirection.Above, 1, HoldSeconds: 0)]);
        using IDisposable watch = store.Watch(RuntimeObservationTargets.TASKS);
        DiagnosticsAnalyzer analyzer = new();
        _ = Assert.Single(analyzer.Analyze(store.History, store.Settings.Rules));

        Assert.True(await store.SwitchAsync(store.Servers[0].Id), "switched");
        _ = Assert.Single(store.Settings.Rules);
        Assert.Empty(analyzer.Analyze(store.History, store.Settings.Rules));
    }

    [Fact]
    public async Task Switch_TwiceInARow_EndsOnTheLastOne()
    {
        FakeServer server = new();
        DashboardStore store = await WithTwoAsync(server);
        TaskCompletionSource first = new();
        server.ConnectGate = first;
        Task<bool> toA = store.SwitchAsync(store.Servers[0].Id);
        server.ConnectGate = null;
        Assert.True(await store.SwitchAsync(store.Servers[1].Id), "back on b");
        first.SetResult();
        Assert.False(await toA, "superseded");
        Assert.Equal("b.example", store.Server?.Label);
        Assert.Equal(ConnectionStatus.Connected, store.Status);
        Assert.Equal(store.Servers[1].Id, server.Servers.CurrentId);
    }

    [Fact]
    public async Task Switch_StopsTheRecordingAndKeepsItsRowsUnderItsOwnServer()
    {
        FakeServer server = new();
        DashboardStore store = await WithTwoAsync(server);
        store.StartRecording();
        using IDisposable watch = store.Watch(RuntimeObservationTargets.TASKS);
        int rows = store.Recorder.RowCount;
        Assert.True(rows > 0, "recorded");

        Assert.True(await store.SwitchAsync(store.Servers[0].Id), "switched");
        Assert.False(store.Recorder.IsRecording, "stopped");
        Assert.Equal(rows, store.Recorder.RowCount);
        Assert.Equal("b.example", store.RecordedServer?.Label);
    }

    [Fact]
    public async Task Switch_WithoutAKey_LeavesTheConnectionAlone()
    {
        FakeServer server = new();
        DashboardStore store = await WithTwoAsync(server);
        _ = server.Keys.Remove(store.Servers[0].Id);
        Assert.False(await store.SwitchAsync(store.Servers[0].Id), "no key");
        Assert.False(store.HasKey(store.Servers[0]), "forgotten");
        Assert.Equal("b.example", store.Server?.Label);
        Assert.Equal(ConnectionStatus.Connected, store.Status);
    }

    [Fact]
    public async Task Disconnect_ForgetsTheKeyOfThatServerOnly()
    {
        FakeServer server = new();
        DashboardStore store = await WithTwoAsync(server);
        await store.DisconnectAsync();
        Assert.Equal(2, store.Servers.Count);
        Assert.True(store.HasKey(store.Servers[0]), "a keeps its key");
        Assert.False(store.HasKey(store.Servers[1]), "b forgot its key");
        Assert.Equal(store.Servers[0].Id, Assert.Single(server.Keys).Key);
    }

    [Fact]
    public async Task Remove_TheOpenServer_DisconnectsAndDropsItsSamples()
    {
        FakeServer server = new();
        DashboardStore store = await WithTwoAsync(server);
        string id = store.Servers[1].Id;
        await store.RemoveServerAsync(id);
        Assert.Equal(ConnectionStatus.Disconnected, store.Status);
        Assert.Null(store.Server);
        Assert.Null(store.Latest);
        Assert.Null(server.Servers.CurrentId);
        Assert.Equal("a.example", Assert.Single(store.Servers).Label);
        Assert.False(server.Keys.ContainsKey(id), "key gone");
    }

    [Fact]
    public async Task Remove_AnotherServer_KeepsTheConnection()
    {
        FakeServer server = new();
        DashboardStore store = await WithTwoAsync(server);
        await store.RemoveServerAsync(store.Servers[0].Id);
        Assert.Equal(ConnectionStatus.Connected, store.Status);
        Assert.Equal("b.example", store.Server?.Label);
        Assert.NotNull(store.Latest);
    }

    [Fact]
    public async Task Rename_KeepsWhatAnotherTabAdded()
    {
        FakeServer server = new();
        DashboardStore store = await WithTwoAsync(server);
        server.Servers = server.Servers.Put(SavedServer.Create(new ServerEndpoint { Host = "c.example" }));
        await store.RenameServerAsync(store.Servers[1].Id, new string('x', 99));
        Assert.Equal(3, server.Servers.Items.Count);
        Assert.Equal(SavedServer.MaxNameLength, store.Server?.Label.Length);
        await store.RenameServerAsync(store.Servers[1].Id, " ");
        Assert.Equal("b.example", store.Server?.Label);
    }

    [Fact]
    public async Task Initialize_OpensTheServerUsedLast()
    {
        FakeServer server = new();
        _ = await WithTwoAsync(server);
        DashboardStore next = new(server, server, server);
        await next.InitializeAsync();
        Assert.Equal(ConnectionStatus.Connected, next.Status);
        Assert.Equal(s_b, server.ConnectedTo);
        Assert.Equal(2, next.Servers.Count);
    }

    // Connected to b, with a saved before it.
    private static async Task<DashboardStore> WithTwoAsync(FakeServer server)
    {
        DashboardStore store = new(server, server, server);
        Assert.True(await store.ConnectAsync(s_a, FakeServer.Key, false), "connected to a");
        Assert.True(await store.ConnectAsync(s_b, s_keyB, false), "connected to b");
        return store;
    }
}
