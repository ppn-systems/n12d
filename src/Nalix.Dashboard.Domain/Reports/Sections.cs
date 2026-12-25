// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Domain.Reports;

/// <summary>
/// The catalog of report sections the dashboard knows how to request and display.
/// </summary>
public static class Sections
{
    /// <summary>Process counters.</summary>
    public static readonly SectionInfo Process = new(RuntimeObservationTargets.PROCESS, RuntimeObservationSections.Process, "process");

    /// <summary>Packet dispatch.</summary>
    public static readonly SectionInfo Dispatch = new(RuntimeObservationTargets.DISPATCH, RuntimeObservationSections.Dispatch, "dispatch");

    /// <summary>Task manager.</summary>
    public static readonly SectionInfo Tasks = new(RuntimeObservationTargets.TASKS, RuntimeObservationSections.Tasks, "tasks");

    /// <summary>Buffer pools.</summary>
    public static readonly SectionInfo Buffers = new(RuntimeObservationTargets.BUFFERS, RuntimeObservationSections.Buffers, "buffers");

    /// <summary>Connections.</summary>
    public static readonly SectionInfo Connections = new(RuntimeObservationTargets.CONNECTIONS, RuntimeObservationSections.Connections, "connections");

    /// <summary>Sessions.</summary>
    public static readonly SectionInfo Sessions = new(RuntimeObservationTargets.SESSIONS, RuntimeObservationSections.Sessions, "sessions");

    /// <summary>Instances.</summary>
    public static readonly SectionInfo Instances = new(RuntimeObservationTargets.INSTANCES, RuntimeObservationSections.Instances, "instances");

    /// <summary>Object pools.</summary>
    public static readonly SectionInfo ObjectPools = new(RuntimeObservationTargets.OBJECT_POOLS, RuntimeObservationSections.ObjectPools, "object-pools");

    /// <summary>Connection guard.</summary>
    public static readonly SectionInfo ConnectionGuard = new(RuntimeObservationTargets.CONNECTION_GUARD, RuntimeObservationSections.ConnectionGuard, "connection-guard");

    /// <summary>Policy rate limiter.</summary>
    public static readonly SectionInfo PolicyRateLimiter = new(RuntimeObservationTargets.POLICY_RATE_LIMITER, RuntimeObservationSections.PolicyRateLimiter, "policy-rate-limiter");

    /// <summary>Token bucket limiter.</summary>
    public static readonly SectionInfo TokenBucketLimiter = new(RuntimeObservationTargets.TOKEN_BUCKET_LIMITER, RuntimeObservationSections.TokenBucketLimiter, "token-bucket-limiter");

    /// <summary>Listeners.</summary>
    public static readonly SectionInfo Listeners = new(RuntimeObservationTargets.LISTENERS, RuntimeObservationSections.Listeners, "listeners");

    /// <summary>Protocols.</summary>
    public static readonly SectionInfo Protocols = new(RuntimeObservationTargets.PROTOCOLS, RuntimeObservationSections.Protocols, "protocols");

    /// <summary>Gets every section in navigation order.</summary>
    public static IReadOnlyList<SectionInfo> All { get; } =
    [
        Process, Dispatch, Connections, Sessions, Tasks, Buffers, ObjectPools,
        Listeners, Protocols, ConnectionGuard, PolicyRateLimiter, TokenBucketLimiter, Instances,
    ];

    /// <summary>
    /// Finds the section that reports a metric, from the first segment of its path.
    /// </summary>
    /// <param name="path">The metric path.</param>
    /// <returns>The section, or <see langword="null"/> for derived or unknown paths.</returns>
    public static SectionInfo? FindByMetric(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        ReadOnlySpan<char> key = KeyOf(path);
        foreach (SectionInfo section in All)
        {
            if (key.SequenceEqual(section.Key))
            {
                return section;
            }
        }

        return null;
    }

    /// <summary>Gets the key of the section of a metric path: its first segment.</summary>
    /// <param name="path">The metric path.</param>
    /// <returns>The segment; the whole path when it has only one.</returns>
    public static ReadOnlySpan<char> KeyOf(ReadOnlySpan<char> path)
    {
        int end = path.IndexOfAny('.', '[');
        return end < 0 ? path : path[..end];
    }

    /// <summary>
    /// Finds a section by its route slug.
    /// </summary>
    /// <param name="slug">The URL segment.</param>
    /// <returns>The section, or <see langword="null"/> when unknown.</returns>
    public static SectionInfo? FindBySlug(string? slug)
    {
        foreach (SectionInfo section in All)
        {
            if (string.Equals(section.Slug, slug, StringComparison.OrdinalIgnoreCase))
            {
                return section;
            }
        }

        return null;
    }
}
