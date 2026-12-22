// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Pages.Shared;

/// <summary>
/// The focus metrics drawn as lanes above each section report, keyed by section key (<c>SectionInfo.Key</c>).
/// </summary>
/// <remarks>
/// Every path is a dot path into the section's report, prefixed with the section key, for example
/// <c>Dispatch.TotalPackets</c>. Sections without a meaningful scalar counter have no entry.
/// </remarks>
public static class SectionHighlights
{
    private static readonly IReadOnlyList<(string Label, string Path)> s_none = [];

    private static readonly Dictionary<string, (string Label, string Path)[]> s_highlights = new(StringComparer.Ordinal)
    {
        ["Process"] =
        [
            ("CPU", "Process.CpuPercent"),
            ("Working set", "Process.WorkingSetBytes"),
            ("Managed heap", "Process.ManagedHeapBytes"),
            ("Allocation rate", "Process.AllocationBytesPerSecond"),
            ("Thread pool threads", "Process.ThreadPoolThreads"),
            ("Lock contentions", "Process.LockContentions"),
        ],
        ["Dispatch"] =
        [
            ("Packets", "Dispatch.TotalPackets"),
            ("Ready connections", "Dispatch.ReadyConnections"),
            ("Running", "Dispatch.PipelineMetrics.ActiveExecutions"),
            ("Avg time", "Dispatch.PipelineMetrics.AverageTimeMs"),
            ("Errors", "Dispatch.PipelineMetrics.TotalErrors"),
            ("Dropped", "Dispatch.PipelineMetrics.TotalDropped"),
        ],
        ["Connections"] =
        [
            ("Connections", "Connections.TotalConnections"),
            ("Ingress", "Connections.IngressBytesPerSecond"),
            ("Egress", "Connections.EgressBytesPerSecond"),
            ("Packets dropped", "Connections.TotalPacketsDropped"),
            ("Pending callbacks", "Connections.AsyncCallback.PendingProcess"),
            ("Timers registered", "Connections.TimingWheel.RegisteredCount"),
        ],
        ["Tasks"] =
        [
            ("Workers running", "Tasks.WorkersRunning"),
            ("Workers", "Tasks.WorkersTotal"),
            ("Recurring jobs", "Tasks.RecurringCount"),
            ("Working set", "Tasks.Memory.WorkingSetMB"),
            ("Threads", "Tasks.Process.Threads"),
            ("Handles", "Tasks.Process.Handles"),
        ],
        ["Sessions"] =
        [
            ("Stores attempted", "Sessions.TotalStoresAttempted"),
            ("Stores succeeded", "Sessions.TotalStoresSucceeded"),
            ("Stores failed", "Sessions.TotalStoresFailed"),
            ("Stores rejected", "Sessions.TotalStoresRejectedByPolicy"),
            ("Consumes attempted", "Sessions.TotalConsumesAttempted"),
            ("Consumes failed", "Sessions.TotalConsumesFailed"),
        ],
        ["Buffers"] =
        [
            ("Rented", "Buffers.RentCount"),
            ("Returned", "Buffers.ReturnCount"),
            ("Outstanding", "Buffers.OutstandingCount"),
            ("Bytes rented", "Buffers.TotalBytesRented"),
            ("Throughput", "Buffers.ThroughputMBps"),
        ],
        ["ObjectPools"] =
        [
            ("Pools", "ObjectPools.PoolCount"),
            ("Gets", "ObjectPools.TotalGetOperations"),
            ("Cache hit rate", "ObjectPools.CacheHitRate"),
            ("Net objects", "ObjectPools.NetObjects"),
            ("Leaked", "ObjectPools.TotalLeaked"),
        ],
        ["Listeners"] =
        [
            ("WebSocket accepted", "Listeners.WEBSOCKET.Metrics.TotalAccepted"),
            ("WebSocket live", "Listeners.WEBSOCKET.WebSocket.LiveConnections"),
            ("WebSocket errors", "Listeners.WEBSOCKET.Metrics.TotalErrors"),
            ("TCP accepted", "Listeners.TCP.Metrics.TotalAccepted"),
            ("TCP rejected", "Listeners.TCP.Metrics.TotalRejected"),
            ("TCP errors", "Listeners.TCP.Metrics.TotalErrors"),
            ("Datagram sessions", "Listeners.DATAGRAM.Sessions"),
            ("Datagrams received", "Listeners.DATAGRAM.Metrics.DatagramsReceived"),
            ("Datagrams dropped", "Listeners.DATAGRAM.Metrics.TotalDropped"),
            ("Datagram errors", "Listeners.DATAGRAM.Metrics.TotalErrors"),
        ],
        ["Protocols"] =
        [
            ("WebSocket messages", "Protocols.WEBSOCKET.TotalMessages"),
            ("WebSocket errors", "Protocols.WEBSOCKET.TotalErrors"),
            ("TCP messages", "Protocols.TCP.TotalMessages"),
            ("TCP errors", "Protocols.TCP.TotalErrors"),
            ("Datagram messages", "Protocols.DATAGRAM.TotalMessages"),
            ("Datagram errors", "Protocols.DATAGRAM.TotalErrors"),
        ],
        ["ConnectionGuard"] =
        [
            ("Tracked endpoints", "ConnectionGuard.TrackedEndpoints"),
            ("Attempts", "ConnectionGuard.TotalAttempts"),
            ("Rejections", "ConnectionGuard.TotalRejections"),
            ("Rejection rate", "ConnectionGuard.RejectionRate"),
            ("Global connections", "ConnectionGuard.GlobalConnections"),
        ],
        ["PolicyRateLimiter"] =
        [
            ("Checks", "PolicyRateLimiter.CheckCounter"),
            ("Hard blocked", "PolicyRateLimiter.SharedEngine.HardBlockedCount"),
            ("Soft warnings", "PolicyRateLimiter.SharedEngine.SoftWarningCount"),
            ("Tracked endpoints", "PolicyRateLimiter.SharedEngine.TrackedEndpoints"),
        ],
        ["TokenBucketLimiter"] =
        [
            ("Tracked endpoints", "TokenBucketLimiter.TrackedEndpoints"),
            ("Peak endpoints", "TokenBucketLimiter.PeakTrackedEndpoints"),
            ("Hard blocked", "TokenBucketLimiter.HardBlockedCount"),
            ("Soft warnings", "TokenBucketLimiter.SoftWarningCount"),
            ("Cleaned", "TokenBucketLimiter.TotalCleaned"),
        ],
        ["Instances"] =
        [
            ("Cached instances", "Instances.CachedInstanceCount"),
            ("Created", "Instances.InstanceCreationCount"),
            ("Cache hits", "Instances.InstanceCacheHitCount"),
            ("Disposables", "Instances.DisposableCount"),
        ],
    };

    /// <summary>
    /// Gets the highlight metrics of a section, in display order. Empty when the section has none.
    /// </summary>
    /// <param name="sectionKey">The section key, for example <c>Dispatch</c>.</param>
    /// <returns>The highlights; never <see langword="null"/>.</returns>
    public static IReadOnlyList<(string Label, string Path)> For(string sectionKey)
    {
        return s_highlights.TryGetValue(sectionKey, out (string Label, string Path)[]? items)
            ? items
            : s_none;
    }
}
