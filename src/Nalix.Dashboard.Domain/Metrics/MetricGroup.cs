// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// Ready-made selections of metrics that answer one question together. A metric may be in several.
/// </summary>
public enum MetricGroup : byte
{
    /// <summary>CPU, memory, threads and locks of the process.</summary>
    CpuMemory,

    /// <summary>Collections, pauses and the managed heap.</summary>
    GarbageCollector,

    /// <summary>Connections, sessions, listeners and bytes in and out.</summary>
    Traffic,

    /// <summary>Dispatch, pipeline and the pools packets come from.</summary>
    Packets,

    /// <summary>Limits, and everything dropped or rejected.</summary>
    Protection
}
