// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// Paths of the metrics the dashboard derives itself, and how items of a list are named in a path.
/// </summary>
public static class MetricPaths
{
    private static readonly string[] s_itemKeys = ["Name", "Type", "Id", "Key"];

    /// <summary>Process CPU usage across all cores, 0–100.</summary>
    public const string CpuPercent = "Process.CpuPercent";

    /// <summary>Managed allocation rate.</summary>
    public const string AllocationBytesPerSecond = "Process.AllocationBytesPerSecond";

    /// <summary>Garbage collections (all generations) per second.</summary>
    public const string GcPerSecond = "Process.GcPerSecond";

    /// <summary>Request round-trip time of the observation request.</summary>
    public const string RoundTripMs = "Dashboard.RoundTripMs";

    /// <summary>Size of the observation payload.</summary>
    public const string PayloadBytes = "Dashboard.PayloadBytes";

    /// <summary>
    /// Gets the key of an array item: its <c>Name</c>, <c>Type</c>, <c>Id</c> or <c>Key</c> string when it has one,
    /// which is stable across samples, otherwise its index.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The key.</returns>
    public static string ItemKey(ReportNode item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Kind == ReportNodeKind.Object)
        {
            foreach (string key in s_itemKeys)
            {
                if (item.Get(key) is { Kind: ReportNodeKind.String, Text: { Length: > 0 } text })
                {
                    return text;
                }
            }
        }

        return item.Name;
    }

    /// <summary>Gets the field at the end of a path, which names the value and its unit.</summary>
    /// <param name="path">The metric path, for example <c>Process.WorkingSetBytes</c>.</param>
    /// <returns>The field, for example <c>WorkingSetBytes</c>.</returns>
    public static string FieldOf(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        // The name of a table row may hold dots itself, but it never comes after the last bracket.
        return path[(path.LastIndexOf('.') + 1)..];
    }
}
