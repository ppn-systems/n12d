// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Pages.Shared;

/// <summary>
/// The focus metrics drawn as lanes above each section report, keyed by section key (<c>SectionInfo.Key</c>).
/// </summary>
/// <remarks>
/// Each lane is named by the text <c>Lane_</c> plus its path. Every path is a dot path into the section's report, prefixed with the section key, for example
/// <c>Dispatch.TotalPackets</c>. Sections without a meaningful scalar counter have no entry.
/// </remarks>
public static class SectionHighlights
{
    private static readonly IReadOnlyList<string> s_none = [];

    private static readonly Dictionary<string, string[]> s_highlights = new(StringComparer.Ordinal)
    {
        ["Process"] =
        [
            "Process.CpuPercent",
            "Process.WorkingSetBytes",
            "Process.ManagedHeapBytes",
            "Process.AllocationBytesPerSecond",
            "Process.ThreadPoolThreads",
            "Process.LockContentions",
        ],
        ["Dispatch"] =
        [
            "Dispatch.TotalPackets",
            "Dispatch.ReadyConnections",
            "Dispatch.PipelineMetrics.ActiveExecutions",
            "Dispatch.PipelineMetrics.AverageTimeMs",
            "Dispatch.PipelineMetrics.TotalErrors",
            "Dispatch.PipelineMetrics.TotalDropped",
        ],
        ["Connections"] =
        [
            "Connections.TotalConnections",
            "Connections.IngressBytesPerSecond",
            "Connections.EgressBytesPerSecond",
            "Connections.TotalPacketsDropped",
            "Connections.AsyncCallback.PendingProcess",
            "Connections.TimingWheel.RegisteredCount",
        ],
        ["Tasks"] =
        [
            "Tasks.WorkersRunning",
            "Tasks.WorkersTotal",
            "Tasks.RecurringCount",
            "Tasks.Memory.WorkingSetMB",
            "Tasks.Process.Threads",
            "Tasks.Process.Handles",
        ],
        ["Sessions"] =
        [
            "Sessions.TotalStoresAttempted",
            "Sessions.TotalStoresSucceeded",
            "Sessions.TotalStoresFailed",
            "Sessions.TotalStoresRejectedByPolicy",
            "Sessions.TotalConsumesAttempted",
            "Sessions.TotalConsumesFailed",
        ],
        ["Buffers"] =
        [
            "Buffers.RentCount",
            "Buffers.ReturnCount",
            "Buffers.OutstandingCount",
            "Buffers.TotalBytesRented",
            "Buffers.ThroughputMBps",
        ],
        ["ObjectPools"] =
        [
            "ObjectPools.PoolCount",
            "ObjectPools.TotalGetOperations",
            "ObjectPools.CacheHitRate",
            "ObjectPools.NetObjects",
            "ObjectPools.TotalLeaked",
        ],
        ["Listeners"] =
        [
            "Listeners.WEBSOCKET.Metrics.TotalAccepted",
            "Listeners.WEBSOCKET.WebSocket.LiveConnections",
            "Listeners.WEBSOCKET.Metrics.TotalErrors",
            "Listeners.TCP.Metrics.TotalAccepted",
            "Listeners.TCP.Metrics.TotalRejected",
            "Listeners.TCP.Metrics.TotalErrors",
            "Listeners.DATAGRAM.Sessions",
            "Listeners.DATAGRAM.Metrics.DatagramsReceived",
            "Listeners.DATAGRAM.Metrics.TotalDropped",
            "Listeners.DATAGRAM.Metrics.TotalErrors",
        ],
        ["Protocols"] =
        [
            "Protocols.WEBSOCKET.TotalMessages",
            "Protocols.WEBSOCKET.TotalErrors",
            "Protocols.TCP.TotalMessages",
            "Protocols.TCP.TotalErrors",
            "Protocols.DATAGRAM.TotalMessages",
            "Protocols.DATAGRAM.TotalErrors",
        ],
        ["ConnectionGuard"] =
        [
            "ConnectionGuard.TrackedEndpoints",
            "ConnectionGuard.TotalAttempts",
            "ConnectionGuard.TotalRejections",
            "ConnectionGuard.RejectionRate",
            "ConnectionGuard.GlobalConnections",
        ],
        ["PolicyRateLimiter"] =
        [
            "PolicyRateLimiter.CheckCounter",
            "PolicyRateLimiter.SharedEngine.HardBlockedCount",
            "PolicyRateLimiter.SharedEngine.SoftWarningCount",
            "PolicyRateLimiter.SharedEngine.TrackedEndpoints",
        ],
        ["TokenBucketLimiter"] =
        [
            "TokenBucketLimiter.TrackedEndpoints",
            "TokenBucketLimiter.PeakTrackedEndpoints",
            "TokenBucketLimiter.HardBlockedCount",
            "TokenBucketLimiter.SoftWarningCount",
            "TokenBucketLimiter.TotalCleaned",
        ],
        ["Instances"] =
        [
            "Instances.CachedInstanceCount",
            "Instances.InstanceCreationCount",
            "Instances.InstanceCacheHitCount",
            "Instances.DisposableCount",
        ],
    };

    /// <summary>
    /// Gets the highlight metrics of a section, in display order. Empty when the section has none.
    /// </summary>
    /// <param name="sectionKey">The section key, for example <c>Dispatch</c>.</param>
    /// <returns>The highlights; never <see langword="null"/>.</returns>
    public static IReadOnlyList<string> For(string sectionKey)
    {
        return s_highlights.TryGetValue(sectionKey, out string[]? items)
            ? items
            : s_none;
    }
}
