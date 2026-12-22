// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Connection;
using Nalix.Dashboard.Application.Logging;
using Nalix.Dashboard.Application.Tests.TestSupport;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Application.Tests.Connection;

/// <summary>
/// Tests for ConnectionSupervisor.
/// </summary>
public sealed class ConnectionSupervisorTests
{
    private static readonly ReconnectPolicy s_fast = new(3, TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(1));

    [Fact]
    public void Policy_DoublesUpToTheMaximum()
    {
        Assert.Equal(TimeSpan.FromSeconds(1), ReconnectPolicy.Default.DelayBefore(0));
        Assert.Equal(TimeSpan.FromSeconds(8), ReconnectPolicy.Default.DelayBefore(3));
        Assert.Equal(TimeSpan.FromSeconds(30), ReconnectPolicy.Default.DelayBefore(1000));
    }

    [Fact]
    public async Task Drop_ReconnectsByItself()
    {
        FakeServer server = new();
        ConnectionSupervisor supervisor = await OpenAsync(server);
        server.Drop("gone");
        Assert.True(supervisor.IsReconnecting, "reconnecting");
        Assert.True(SpinWait.SpinUntil(() => supervisor.Status == ConnectionStatus.Connected, 5000), "connected again");
        Assert.False(supervisor.IsReconnecting, "settled");
        Assert.Equal(2, server.Connects);
    }

    [Fact]
    public async Task ReportFailure_ReconnectsOnlyAtTheThreshold()
    {
        FakeServer server = new();
        ConnectionSupervisor supervisor = await OpenAsync(server);
        supervisor.ReportFailure(new Notice(NoticeCode.TimedOut));
        supervisor.ReportFailure(new Notice(NoticeCode.TimedOut));
        Assert.Equal(ConnectionStatus.Connected, supervisor.Status);
        supervisor.ReportSuccess();
        Assert.Null(supervisor.Error);

        for (int i = 0; i < 3; i++)
        {
            supervisor.ReportFailure(new Notice(NoticeCode.TimedOut));
        }

        Assert.True(SpinWait.SpinUntil(() => server.Connects == 2, 5000), "reopened");
    }

    [Fact]
    public async Task Disconnect_WhileConnecting_StaysDisconnected()
    {
        FakeServer server = new() { ConnectGate = new TaskCompletionSource() };
        ConnectionSupervisor supervisor = new(server, new EventLog(), s_fast);
        bool opened = false;
        supervisor.Opened += () => opened = true;

        Task<bool> connecting = supervisor.ConnectAsync(new ServerEndpoint(), Key());
        await supervisor.DisconnectAsync();
        server.ConnectGate.SetResult();

        Assert.False(await connecting, "late success is ignored");
        Assert.False(opened, "never opened");
        Assert.Equal(ConnectionStatus.Disconnected, supervisor.Status);
    }

    [Fact]
    public async Task RetryNow_EndsTheWait()
    {
        FakeServer server = new();
        ReconnectPolicy patient = new(3, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5));
        ConnectionSupervisor supervisor = new(server, new EventLog(), patient);
        Assert.True(await supervisor.ConnectAsync(new ServerEndpoint(), Key()), "connected");
        server.Drop("gone");
        supervisor.RetryNow();
        Assert.True(SpinWait.SpinUntil(() => supervisor.Status == ConnectionStatus.Connected, 5000), "connected without the wait");
    }

    private static AccessKey Key() => AccessKey.TryParse(FakeServer.Key, out AccessKey? key) ? key : throw new InvalidOperationException();

    private static async Task<ConnectionSupervisor> OpenAsync(FakeServer server)
    {
        ConnectionSupervisor supervisor = new(server, new EventLog(), s_fast);
        Assert.True(await supervisor.ConnectAsync(new ServerEndpoint(), Key()), "connected");
        return supervisor;
    }
}
