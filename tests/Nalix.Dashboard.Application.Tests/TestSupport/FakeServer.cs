// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Application.Settings;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.TestKit;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Application.Tests.TestSupport;

/// <summary>
/// An in-memory stand-in for the transport and the settings store.
/// </summary>
internal sealed class FakeServer : IObservabilityConnection, ISnapshotSource, ISettingsStore
{
    public static readonly string Key = new('a', AccessKey.HexLength);

    private long _time = 1000;

    public event Action<Notice>? Disconnected;

    public bool IsConnected { get; private set; }

    public int Connects { get; private set; }

    public string? SampleError { get; set; }

    /// <summary>When set, connecting waits for it.</summary>
    public TaskCompletionSource? ConnectGate { get; set; }

    /// <summary>What the next samples report.</summary>
    public string Report { get; set; } = """{"Process":{"UptimeMs":5}}""";

    /// <summary>The time between two samples.</summary>
    public long StepMs { get; set; } = 1000;

    public DashboardSettings Settings { get; set; } = new() { IntervalMs = 60_000 };

    public RuntimeObservationTargets LastTargets { get; private set; }

    /// <summary>When set, sampling waits for it.</summary>
    public TaskCompletionSource? SampleGate { get; set; }

    /// <summary>The address of the last connection.</summary>
    public ServerEndpoint? ConnectedTo { get; private set; }

    /// <summary>The stored keys by server identity.</summary>
    public Dictionary<string, string> Keys { get; } = [];

    public ServerList Servers { get; set; } = new();

    public void Drop(string reason)
    {
        IsConnected = false;
        Disconnected?.Invoke(new Notice(NoticeCode.Raw, reason));
    }

    public async Task ConnectAsync(ServerEndpoint endpoint, AccessKey accessKey, Action<ConnectionStatus>? progress, CancellationToken ct)
    {
        Connects++;
        if (ConnectGate is { } gate)
        {
            // Ignores ct on purpose: a transport may finish after it was cancelled.
            await gate.Task;
        }

        ConnectedTo = endpoint;
        IsConnected = true;
    }

    public Task DisconnectAsync()
    {
        IsConnected = false;
        return Task.CompletedTask;
    }

    public async Task<ObservationSnapshot> SampleAsync(RuntimeObservationTargets targets, CancellationToken ct)
    {
        LastTargets = targets;
        if (SampleGate is { } gate)
        {
            // Ignores ct on purpose: an answer may arrive after nobody waits for it.
            await gate.Task;
        }

        return SampleError is { } error
            ? throw new InvalidOperationException(error)
            : ReportFixtures.Snapshot(_time += StepMs, Report);
    }

    public ValueTask<DashboardSettings> LoadAsync() => ValueTask.FromResult(Settings);

    public ValueTask SaveAsync(DashboardSettings settings) => ValueTask.CompletedTask;

    public ValueTask<ServerList> LoadServersAsync() => ValueTask.FromResult(Servers);

    public ValueTask SaveServersAsync(ServerList servers)
    {
        Servers = servers;
        return ValueTask.CompletedTask;
    }

    public ValueTask<string?> LoadKeyAsync(string serverId) => ValueTask.FromResult(Keys.GetValueOrDefault(serverId));

    public ValueTask SaveKeyAsync(string serverId, string? key, bool remember)
    {
        _ = Keys.Remove(serverId);
        if (key is not null)
        {
            Keys.Add(serverId, key);
        }

        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
