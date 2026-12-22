// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Connection;
using Nalix.Dashboard.Application.Logging;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Tests.TestSupport;

namespace Nalix.Dashboard.Tests.Application.Connection;

/// <summary>
/// Tests for ConnectionSupervisor.
/// </summary>
public sealed class ConnectionSupervisorTests
{
    private static readonly ReconnectPolicy s_fast = new(3, TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(1));

    [Test]
    public void Policy_DoublesUpToTheMaximum()
    {
        Check.Equal(TimeSpan.FromSeconds(1), ReconnectPolicy.Default.DelayBefore(0));
        Check.Equal(TimeSpan.FromSeconds(8), ReconnectPolicy.Default.DelayBefore(3));
        Check.Equal(TimeSpan.FromSeconds(30), ReconnectPolicy.Default.DelayBefore(1000));
    }

    [Test]
    public void Drop_ReconnectsByItself()
    {
        FakeServer server = new();
        ConnectionSupervisor supervisor = Open(server);
        server.Drop("gone");
        Check.True(supervisor.IsReconnecting, "reconnecting");
        Check.True(SpinWait.SpinUntil(() => supervisor.Status == ConnectionStatus.Connected, 5000), "connected again");
        Check.True(!supervisor.IsReconnecting, "settled");
        Check.Equal(2, server.Connects);
    }

    [Test]
    public void ReportFailure_ReconnectsOnlyAtTheThreshold()
    {
        FakeServer server = new();
        ConnectionSupervisor supervisor = Open(server);
        supervisor.ReportFailure("timeout");
        supervisor.ReportFailure("timeout");
        Check.Equal(ConnectionStatus.Connected, supervisor.Status);
        supervisor.ReportSuccess();
        Check.Equal(null, supervisor.Error);

        for (int i = 0; i < 3; i++)
        {
            supervisor.ReportFailure("timeout");
        }

        Check.True(SpinWait.SpinUntil(() => server.Connects == 2, 5000), "reopened");
    }

    [Test]
    public void Disconnect_WhileConnecting_StaysDisconnected()
    {
        FakeServer server = new() { ConnectGate = new TaskCompletionSource() };
        ConnectionSupervisor supervisor = new(server, new EventLog(), s_fast);
        bool opened = false;
        supervisor.Opened += () => opened = true;

        Task<bool> connecting = supervisor.ConnectAsync(new ServerEndpoint(), Key());
        supervisor.DisconnectAsync().GetAwaiter().GetResult();
        server.ConnectGate.SetResult();

        Check.True(!connecting.GetAwaiter().GetResult(), "late success is ignored");
        Check.True(!opened, "never opened");
        Check.Equal(ConnectionStatus.Disconnected, supervisor.Status);
    }

    private static AccessKey Key() => AccessKey.TryParse(FakeServer.Key, out AccessKey? key) ? key : throw new InvalidOperationException();

    private static ConnectionSupervisor Open(FakeServer server)
    {
        ConnectionSupervisor supervisor = new(server, new EventLog(), s_fast);
        Check.True(supervisor.ConnectAsync(new ServerEndpoint(), Key()).GetAwaiter().GetResult(), "connected");
        return supervisor;
    }
}
