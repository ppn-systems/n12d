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
        ("PerSecond", "1/s"), ("MBps", "MiB/s"), ("MB", "MiB"),
        ("Ms", "ms"), ("Us", "µs"), ("Seconds", "s"), ("Secs", "s"), ("Days", "d"), ("Ticks", "ticks"),
        ("HitRate", "%"), ("RejectionRate", "%"), ("CpuThreshold", "%"), ("Permille", "‰"),
        ("Throughput", "1/s"), ("CreationRate", "1/s"), ("EWMARate", "1/s"),
    ];

    /// <summary>Tells whether a metric is bytes per second, as <c>BytesRentedPerSecond</c> is.</summary>
    /// <param name="field">The field name.</param>
    /// <returns><see langword="true"/> when it names bytes and ends in <c>PerSecond</c>.</returns>
    public static bool IsByteRate(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return field.EndsWith("PerSecond", StringComparison.Ordinal) && field.Contains("Bytes", StringComparison.Ordinal);
    }

    /// <summary>Tells whether a metric is a size in bytes, as <c>TotalBytesSent</c> and <c>CongestionWindow</c> are.</summary>
    /// <param name="field">The field name.</param>
    /// <returns><see langword="true"/> for a number of bytes, and not for bytes per second.</returns>
    public static bool IsByteCount(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return (field.Contains("Bytes", StringComparison.Ordinal) || field.EndsWith("CongestionWindow", StringComparison.Ordinal))
            && !field.EndsWith("PerSecond", StringComparison.Ordinal);
    }

    /// <summary>Gets the unit of a metric.</summary>
    /// <param name="path">The metric path or its last part.</param>
    /// <returns>The unit, or an empty text for a plain number.</returns>
    public static string Of(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        string field = MetricPaths.FieldOf(path);
        if (IsByteRate(field))
        {
            return "bytes/s";
        }

        foreach ((string ending, string unit) in s_endings)
        {
            if (field.EndsWith(ending, StringComparison.Ordinal))
            {
                return unit;
            }
        }

        // "TotalBytesSent" and "PercentTimeInGc" name the unit in the middle or in front.
        return IsByteCount(field) ? "bytes" : field.Contains("Percent", StringComparison.Ordinal) ? "%" : string.Empty;
    }
}
