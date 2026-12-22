// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Reports;

/// <summary>
/// Puts the pools the server calls unhealthy before the others.
/// </summary>
/// <remarks>
/// The server lists them in <c>UnhealthyPools</c>: pools that were empty for more than a tenth of their gets, in at least
/// two health checks in a row.
/// </remarks>
public static class PoolReport
{
    private const string Unhealthy = "UnhealthyPools";
    private const string All = "Pools";

    /// <summary>Gets the type names of the unhealthy pools.</summary>
    /// <param name="report">The report of the object pools.</param>
    /// <returns>The names without their namespace; empty when every pool is fine.</returns>
    public static IReadOnlyList<string> UnhealthyTypes(ReportNode report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return report.Get(Unhealthy) is { } pools ? [.. pools.Children.Select(static p => SHORT(TYPE(p)))] : [];
    }

    /// <summary>Orders the report so that what is wrong comes first.</summary>
    /// <param name="report">The report of the object pools.</param>
    /// <returns>The same content; the same object when nothing is unhealthy.</returns>
    public static ReportNode UnhealthyFirst(ReportNode report)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (report.Get(Unhealthy) is not { Children.Count: > 0 } unhealthy || report.Get(All) is not { } pools)
        {
            return report;
        }

        HashSet<string> types = [.. unhealthy.Children.Select(TYPE)];
        ReportNode sorted = ReportNode.CreateArray(All, [.. pools.Children.OrderByDescending(p => types.Contains(TYPE(p)))]);
        return ReportNode.CreateObject(report.Name, [.. report.Children
            .Where(child => child != unhealthy)
            .SelectMany(child => child == pools ? (IEnumerable<ReportNode>)[unhealthy, sorted] : [child])]);
    }

    private static string TYPE(ReportNode pool) => pool.Get("Type")?.Text ?? string.Empty;

    private static string SHORT(string type) => type[(type.LastIndexOf('.') + 1)..];
}
