// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// Sorts metric paths into <see cref="MetricGroup"/>. New fields of the server find their group by name.
/// </summary>
public static class MetricGroups
{
    private static readonly string[] s_heap =
    [
        "Process.ManagedHeapBytes", "Process.HeapSizeBytes", "Process.CommittedBytes", "Process.FragmentedBytes",
        "Process.TotalAllocatedBytes", MetricPaths.AllocationBytesPerSecond,
    ];

    /// <summary>Tells whether a metric belongs to a group.</summary>
    /// <param name="group">The group.</param>
    /// <param name="path">The metric path.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public static bool Contains(MetricGroup group, string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return group switch
        {
            MetricGroup.CpuMemory => IN(path, "Process.") ? !IS_COLLECTION(path) : IN(path, "Tasks.Memory."),
            MetricGroup.GarbageCollector => IS_COLLECTION(path) || s_heap.Contains(path),
            MetricGroup.Traffic => IN(path, "Connections.") || IN(path, "Sessions.") || IN(path, "Listeners.") || IN(path, "Protocols."),
            MetricGroup.Packets => IN(path, "Dispatch.") || IN(path, "Buffers.") || IN(path, "ObjectPools."),
            MetricGroup.Protection => IN(path, "ConnectionGuard.") || IN(path, "ConcurrencyGate.") || IN(path, "PolicyRateLimiter.") || IN(path, "TokenBucketLimiter.")
                || path.Contains("Dropped", StringComparison.Ordinal) || path.Contains("Reject", StringComparison.Ordinal),
            _ => false,
        };
    }

    private static bool IS_COLLECTION(string path) => IN(path, "Process.Gc") || IN(path, "Process.Gen");

    private static bool IN(string path, string prefix) => path.StartsWith(prefix, StringComparison.Ordinal);
}
