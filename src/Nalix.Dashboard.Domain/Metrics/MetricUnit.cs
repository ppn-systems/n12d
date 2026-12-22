// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// The unit a metric's name implies, for files that hold raw numbers.
/// </summary>
public static class MetricUnit
{
    // The first match decides, so longer endings come before the shorter ones they end with.
    private static readonly (string Ending, string Unit)[] s_endings =
    [
        ("BytesPerSecond", "bytes/s"), ("BytesRentedPerSecond", "bytes/s"), ("PerSecond", "1/s"), ("MBps", "MiB/s"), ("MB", "MiB"),
        ("Ms", "ms"), ("Us", "µs"), ("Seconds", "s"), ("Secs", "s"), ("Days", "d"), ("Ticks", "ticks"),
        ("HitRate", "%"), ("RejectionRate", "%"), ("CpuThreshold", "%"), ("Permille", "‰"),
        ("Throughput", "1/s"), ("CreationRate", "1/s"), ("EWMARate", "1/s"),
    ];

    /// <summary>Gets the unit of a metric.</summary>
    /// <param name="path">The metric path or its last part.</param>
    /// <returns>The unit, or an empty text for a plain number.</returns>
    public static string Of(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        string field = MetricPaths.FieldOf(path);
        foreach ((string ending, string unit) in s_endings)
        {
            if (field.EndsWith(ending, StringComparison.Ordinal))
            {
                return unit;
            }
        }

        // "TotalBytesSent" and "PercentTimeInGc" name the unit in the middle or in front.
        return field.Contains("Bytes", StringComparison.Ordinal) ? "bytes" : field.Contains("Percent", StringComparison.Ordinal) ? "%" : string.Empty;
    }
}
