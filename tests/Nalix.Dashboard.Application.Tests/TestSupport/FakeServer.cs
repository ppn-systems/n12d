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

    public RuntimeObservationTargets LastTargets { get; private set; }

    public string? StoredKey { get; private set; }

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

        IsConnected = true;
    }

    public Task DisconnectAsync()
    {
        IsConnected = false;
        return Task.CompletedTask;
    }

    public Task<ObservationSnapshot> SampleAsync(RuntimeObservationTargets targets, CancellationToken ct)
    {
        LastTargets = targets;
        return SampleError is { } error
            ? Task.FromException<ObservationSnapshot>(new InvalidOperationException(error))
            : Task.FromResult(ReportFixtures.Snapshot(_time += 1000, """{"Process":{"UptimeMs":5}}"""));
    }

    public ValueTask<DashboardSettings> LoadAsync() => ValueTask.FromResult(new DashboardSettings { IntervalMs = 60_000 });

    public ValueTask SaveAsync(DashboardSettings settings) => ValueTask.CompletedTask;

    public ValueTask<string?> LoadKeyAsync() => ValueTask.FromResult(StoredKey);

    public ValueTask SaveKeyAsync(string? key, bool remember)
    {
        StoredKey = key;
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
