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
        ("BytesPerSecond", "bytes/s"), ("BytesRentedPerSecond", "bytes/s"), ("MBps", "MiB/s"), ("Bytes", "bytes"),
        ("BytesSent", "bytes"), ("BytesReceived", "bytes"), ("BytesRented", "bytes"), ("MB", "MiB"),
        ("PerSecond", "1/s"), ("Percent", "%"), ("HitRate", "%"), ("RejectionRate", "%"),
        ("Ms", "ms"), ("Seconds", "s"), ("Days", "d"), ("Ticks", "ticks"),
    ];

    /// <summary>Gets the unit of a metric.</summary>
    /// <param name="path">The metric path or its last part.</param>
    /// <returns>The unit, or an empty text for a plain number.</returns>
    public static string Of(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        foreach ((string ending, string unit) in s_endings)
        {
            if (path.EndsWith(ending, StringComparison.Ordinal))
            {
                return unit;
            }
        }

        return string.Empty;
    }
}
