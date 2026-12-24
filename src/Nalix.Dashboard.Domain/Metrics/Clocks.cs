// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Frozen;

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// The fields of the reports that only tell the time: how long something has been running, or when it last happened.
/// </summary>
/// <remarks>
/// They are listed and not guessed, like <see cref="Counters"/>: <c>Connections.AverageUptimeSeconds</c> is the age of the
/// connections that are open, and falls when new ones arrive. A clock moves without anything happening, so nothing in it
/// is worth analysing.
/// </remarks>
public static class Clocks
{
    private static readonly FrozenSet<string> s_paths = new[]
    {
        "Process.UptimeMs", "ObjectPools.UptimeSeconds", "Tasks.Process.UptimeDays", "ObjectPools.LastHealthCheckTicks",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Tells whether a metric is a clock.</summary>
    /// <param name="path">The metric path, for example <c>Process.UptimeMs</c>.</param>
    /// <returns><see langword="true"/> when its value is a time.</returns>
    public static bool Contains(string path) => s_paths.Contains(path);
}
