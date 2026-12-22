// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Metrics;

namespace Nalix.Dashboard.Domain.Tests.Metrics;

/// <summary>
/// Tests for MetricGroups and MetricUnit.
/// </summary>
public sealed class MetricGroupsTests
{
    [Theory]
    [InlineData("Process.CpuPercent", "CpuMemory")]
    [InlineData("Process.ManagedHeapBytes", "CpuMemory,GarbageCollector")]
    [InlineData("Process.Gen2Collections", "GarbageCollector")]
    [InlineData("Connections.TotalPacketsDropped", "Traffic,Protection")]
    [InlineData("Dispatch.PipelineMetrics.AverageTimeMs", "Packets")]
    [InlineData("ConnectionGuard.TrackedEndpoints", "Protection")]
    public void Contains_SortsByName(string path, string expected)
        => Assert.Equal(expected, string.Join(',', Enum.GetValues<MetricGroup>().Where(g => MetricGroups.Contains(g, path))));

    [Theory]
    [InlineData("Process.CpuPercent", "%")]
    [InlineData("Process.WorkingSetBytes", "bytes")]
    [InlineData("Connections.IngressBytesPerSecond", "bytes/s")]
    [InlineData("Process.GcPerSecond", "1/s")]
    [InlineData("Process.UptimeMs", "ms")]
    [InlineData("Tasks.Memory.WorkingSetMB", "MiB")]
    [InlineData("Connections.TotalBytesSent", "bytes")]
    [InlineData("Buffers.BytesRentedPerSecond", "bytes/s")]
    [InlineData("Dispatch.WaitUs", "µs")]
    [InlineData("Sessions.TimeoutSecs", "s")]
    [InlineData("Listeners.LossPermille", "‰")]
    [InlineData("Dispatch.Throughput", "1/s")]
    [InlineData("Connections.TotalConnections", "")]
    public void Unit_FollowsTheName(string path, string expected) => Assert.Equal(expected, MetricUnit.Of(path));
}
