// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Frozen;

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// The fields of the reports that only ever count up while the server runs.
/// </summary>
/// <remarks>
/// They are listed and not guessed: <c>Dispatch.TotalPackets</c> is the length of a queue and
/// <c>TokenBucketLimiter.HardBlockedCount</c> the number of addresses blocked right now, whatever the names suggest.
/// The meaning of each field comes from its <c>WriteReportData</c> in the Nalix sources.
/// </remarks>
public static class Counters
{
    // By section, then by field: nested objects and table rows share the names of their section.
    private static readonly FrozenDictionary<string, FrozenSet<string>> s_fields = new Dictionary<string, FrozenSet<string>>(StringComparer.Ordinal)
    {
        ["Process"] = SET("TotalAllocatedBytes", "Gen0Collections", "Gen1Collections", "Gen2Collections", "ThreadPoolCompletedItems", "LockContentions",
            "CpuTimeMs", "GcTotalPauseMs"),
        ["Dispatch"] = SET("WakeSignals", "WakeReads", "TotalExecutions", "TotalDropped", "TotalErrors", "DeserializationErrors",
            "HandlerErrors", "Timeouts", "Denied", "TotalTimeMs"),
        ["Connections"] = SET(
            "TotalBytesSent", "TotalBytesReceived", "TotalPacketsDropped", "TotalInvoked", "Dropped", "SlowCallbacks", "FairnessCollisions",
            "FairnessEvictions", "TotalRegistrations", "TotalUnregistrations", "TotalTimeouts", "TotalStaleSkips"),
        ["Tasks"] = SET(
            "CompletedWorkItems", "GCGen0", "GCGen1", "GCGen2", "WorkerCompletionCount", "WorkerErrorCount", "RecurringExecutionCount",
            "RecurringErrorCount", "TotalRuns"),
        ["Sessions"] = SET(
            "TotalStoresAttempted", "TotalStoresSucceeded", "TotalStoresFailed", "TotalStoresRejectedByPolicy", "TotalConsumesAttempted",
            "TotalConsumesSucceeded", "TotalConsumesFailed", "TotalStored", "TotalConsumed", "TotalExpired", "TotalEvicted", "TotalReplaced",
            "TotalDiscarded"),
        ["Buffers"] = SET("RentCount", "ReturnCount", "TotalBytesRented"),
        ["ObjectPools"] = SET(
            "TotalGetOperations", "TotalReturnOperations", "TotalCacheHits", "TotalCacheMisses", "TotalCreated", "TotalDisposed", "TotalLeaked",
            "Gets", "Hits", "Misses", "Trimmed", "Dropped"),
        ["Listeners"] = SET(
            "TotalAccepted", "TotalRejected", "QueueFullRejections", "LimiterRejections", "TotalErrors", "ProxyProtocolErrors", "TicketsIssued",
            "TicketsExpired", "TotalGuardRejections", "DatagramsReceived", "BytesReceived", "TotalDropped", "DroppedMalformed", "DroppedUnknown",
            "DroppedUnauthenticated", "Fired", "StaleSkips"),
        ["Protocols"] = SET("TotalMessages", "TotalMessagesSent", "TotalErrors"),
        ["ConnectionGuard"] = SET("TotalAttempts", "TotalRejections", "TotalCleaned"),
        ["PolicyRateLimiter"] = SET("CheckCounter", "TotalCleaned"),
        ["TokenBucketLimiter"] = SET("TotalCleaned"),
        ["Instances"] = SET("InstanceCreationCount", "InstanceCacheHitCount", "SlotsInvalidated", "TotalGetOrCreateCalls"),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Tells whether a metric is a counter.</summary>
    /// <param name="path">The metric path, for example <c>Sessions.TotalStoresAttempted</c>.</param>
    /// <returns><see langword="true"/> when its value is a total since the server started.</returns>
    public static bool Contains(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        int section = path.IndexOf('.', StringComparison.Ordinal);

        // Listeners.DATAGRAM.Engines sums the sessions that are open now, so it falls when one closes.
        // Looked up as spans, because the metric page asks at every sample.
        return section > 0 && !path.Contains(".Engines.", StringComparison.Ordinal)
            && s_fields.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(path.AsSpan(0, section), out FrozenSet<string>? fields)
            && fields.GetAlternateLookup<ReadOnlySpan<char>>().Contains(path.AsSpan(path.LastIndexOf('.') + 1));
    }

    private static FrozenSet<string> SET(params string[] fields) => fields.ToFrozenSet(StringComparer.Ordinal);
}
