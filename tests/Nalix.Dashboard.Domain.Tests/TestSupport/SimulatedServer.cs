// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.TestKit;

namespace Nalix.Dashboard.Domain.Tests.TestSupport;

/// <summary>
/// A server that behaves like a real calm one: two cores, idle most of the time, bursting in everything it does, and reached
/// over the internet. Trouble is added by overriding a value once <see cref="Second"/> says so.
/// </summary>
internal sealed class SimulatedServer(int seed)
{
    private const double MiB = 1024 * 1024;
    private const double Uptime = 14 * 86_400_000.0;

    private readonly Random _random = new(seed);
    private double _cpuMs = 5_000_000;
    private double _allocated = 4e12;
    private double _heap = 220;
    private double _workingSet = 960;
    private double _connections = 6;
    private int _threads = 4;

    /// <summary>The history the server is recorded into.</summary>
    public MetricHistory History { get; } = new(600);

    /// <summary>Seconds since the first sample.</summary>
    public int Second { get; private set; }

    public Func<int, double>? Cpu { get; init; }

    public Func<int, double>? Latency { get; init; }

    public Func<int, double>? Queue { get; init; }

    public Func<int, double>? Heap { get; init; }

    public Func<int, double>? Errors { get; init; }

    public Func<int, double>? Ingress { get; init; }

    public Func<int, double>? Egress { get; init; }

    /// <summary>MiB allocated within the second.</summary>
    public Func<int, double>? Allocation { get; init; }

    public Func<int, double>? Connections { get; init; }

    public Func<int, int>? Threads { get; init; }

    public Func<int, int>? Timers { get; init; }

    public Func<int, int>? Collections { get; init; }

    public double UptimeMs { get; init; } = Uptime;

    /// <summary>Records a number of samples, one a second.</summary>
    public SimulatedServer Run(int seconds)
    {
        for (int i = 0; i < seconds; i++)
        {
            STEP();
            Second++;
        }

        return this;
    }

    /// <summary>Lets time pass without a sample, as when the computer with the browser sleeps.</summary>
    public SimulatedServer Sleep(int seconds)
    {
        Second += seconds;
        return this;
    }

    private void STEP()
    {
        double cpu = CHANCE(0.04) ? BETWEEN(10, 40) : BETWEEN(0, 5);
        _cpuMs += (Cpu?.Invoke(Second) ?? cpu) / 100 * 2 * 1000;

        double allocation = CHANCE(0.1) ? BETWEEN(1, 15) : BETWEEN(0, 0.2);
        _allocated += (Allocation?.Invoke(Second) ?? (Second is 97 or 260 ? 170 : allocation)) * MiB;

        _heap = _heap > 255 || CHANCE(0.004) ? BETWEEN(210, 216) : _heap + BETWEEN(0, 0.6);
        _workingSet = Second == 200 ? 880 : Math.Min(1000, _workingSet + BETWEEN(-0.6, 1.1));
        _connections = Math.Clamp(_connections + (CHANCE(0.05) ? BETWEEN(-1.5, 1.5) : 0), 5, 7);
        _threads = Math.Clamp(_threads + (CHANCE(0.1) ? _random.Next(-1, 2) : 0), 3, 6);
        double egress = CHANCE(0.25) ? BETWEEN(20, 190) * 1024 : BETWEEN(0, 600);
        double latency = CHANCE(0.06) ? BETWEEN(300, 660) : BETWEEN(110, 200);
        double queued = CHANCE(0.01) ? 1 : 0;

        string json = string.Create(CultureInfo.InvariantCulture, $$$"""
            {"Process":{"UptimeMs":{{{UptimeMs + (Second * 1000)}}},"ProcessorCount":2,"CpuTimeMs":{{{(long)_cpuMs}}},"TotalAllocatedBytes":{{{(long)_allocated}}},
            "Gen0Collections":{{{Collections?.Invoke(Second) ?? 4000 + (Second / 120)}}},"Gen1Collections":900,"Gen2Collections":60,"GcPauseTimePercent":0.1,
            "ManagedHeapBytes":{{{(long)((Heap?.Invoke(Second) ?? _heap) * MiB)}}},"WorkingSetBytes":{{{(long)(_workingSet * MiB)}}},
            "ThreadPoolThreads":{{{Threads?.Invoke(Second) ?? _threads}}},"ThreadPoolPendingItems":{{{queued}}},"ActiveTimers":{{{Timers?.Invoke(Second) ?? 20 + _random.Next(0, 5)}}}},
            "Dispatch":{"TotalPackets":{{{Queue?.Invoke(Second) ?? 0}}},"PipelineMetrics":{"ActiveExecutions":{{{_random.Next(0, 3)}}},"TotalErrors":{{{Errors?.Invoke(Second) ?? 0}}},"TotalDropped":0}},
            "Connections":{"TotalConnections":{{{Math.Round(Connections?.Invoke(Second) ?? _connections)}}},"EgressBytesPerSecond":{{{Egress?.Invoke(Second) ?? egress}}},"IngressBytesPerSecond":{{{Ingress?.Invoke(Second) ?? egress / 6}}},"TotalPacketsDropped":0}}
            """);
        ObservationSnapshot snapshot = ReportFixtures.Snapshot(SeriesFixtures.At(Second), json);
        History.Record(snapshot with { RoundTripMs = Latency?.Invoke(Second) ?? latency }, 1000);
    }

    private bool CHANCE(double share) => _random.NextDouble() < share;

    private double BETWEEN(double low, double high) => low + (_random.NextDouble() * (high - low));
}
