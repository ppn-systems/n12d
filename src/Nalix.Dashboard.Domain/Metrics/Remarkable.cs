// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Frozen;
using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// How much a reported number should stand out.
/// </summary>
public enum Remark : byte
{
    /// <summary>A number like any other.</summary>
    None,

    /// <summary>Worth a look, though the server may be fine.</summary>
    Notable,

    /// <summary>The server itself reports a problem.</summary>
    Problem,
}

/// <summary>
/// Knows which numbers of a report say more than their size: failures as a share of the attempts, and a few values that
/// should catch the eye. They are lifetime figures, so none of them is an alarm.
/// </summary>
public static class Remarkable
{
    private const double NotableShare = 20;

    // One failure of two attempts says nothing yet.
    private const double MinAttempts = 20;
    private const double SlowMs = 1000;

    // What went wrong, and what it is counted against: the first one that the same object reports.
    private static readonly FrozenDictionary<string, Attempts> s_wholes = new Dictionary<string, Attempts>(StringComparer.Ordinal)
    {
        ["TotalConsumesFailed"] = Within("TotalConsumesAttempted"),
        ["TotalStoresFailed"] = Within("TotalStoresAttempted"),
        ["TotalStoresRejectedByPolicy"] = Within("TotalStoresAttempted"),
        ["TotalRejections"] = Within("TotalAttempts"),
        ["TotalErrors"] = Within("TotalExecutions", "TotalMessages"),
        ["TotalDropped"] = Within("DatagramsReceived"),

        // A refused callback is not counted as invoked.
        ["Dropped"] = Beside("TotalInvoked"),
        ["SlowCallbacks"] = Within("TotalInvoked"),
        ["TotalCacheMisses"] = Within("TotalGetOperations"),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Gets the share of a failure count among the attempts reported beside it.</summary>
    /// <param name="parent">The object that reports both.</param>
    /// <param name="field">The field with the failures.</param>
    /// <returns>The percentage, or NaN when the field is no such count or there were too few attempts.</returns>
    public static double Share(ReportNode parent, string field)
    {
        ArgumentNullException.ThrowIfNull(parent);
        return s_wholes.TryGetValue(field, out Attempts attempts) && parent.Get(field) is { } part
            ? SHARE(part.Number, attempts, name => parent.Get(name)?.Number, out _)
            : double.NaN;
    }

    /// <summary>Gets the share of a failure count among the attempts, from the current values.</summary>
    /// <param name="history">The samples.</param>
    /// <param name="path">The metric path of the failures.</param>
    /// <param name="whole">Receives the field with the attempts; empty without a share.</param>
    /// <returns>The percentage, or NaN when the metric is no such count or there were too few attempts.</returns>
    public static double Share(MetricHistory history, string path, out string whole)
    {
        ArgumentNullException.ThrowIfNull(history);
        whole = string.Empty;
        string field = MetricPaths.FieldOf(path);
        double part = history.Current(path);
        return s_wholes.TryGetValue(field, out Attempts attempts) && double.IsFinite(part)
            ? SHARE(part, attempts, name => history.Current(path[..^field.Length] + name) is var count && double.IsFinite(count) ? count : null, out whole)
            : double.NaN;
    }

    /// <summary>Tells whether a share is large enough to stand out.</summary>
    /// <param name="percent">The percentage.</param>
    /// <returns><see langword="true"/> from one in five.</returns>
    public static bool IsShare(double percent) => percent >= NotableShare;

    /// <summary>Tells how much a value should stand out.</summary>
    /// <param name="field">The field name.</param>
    /// <param name="value">The value.</param>
    /// <returns>The remark.</returns>
    public static Remark Of(string field, double value) => field switch
    {
        "UnhealthyPoolCount" when value > 0 => Remark.Problem,
        "TotalLeaked" or "HandlerErrors" or "Timeouts" or "Denied" when value > 0 => Remark.Notable,
        "AverageTimeMs" or "P95TimeMs" or "AverageWorkerWaitTimeMs" when value >= SlowMs => Remark.Notable,
        _ => Remark.None,
    };

    private static double SHARE(double part, Attempts attempts, Func<string, double?> read, out string field)
    {
        foreach (string name in attempts.Fields)
        {
            if (read(name) is { } count)
            {
                double whole = attempts.HoldsFailures ? count : count + part;
                field = name;
                return whole >= MinAttempts ? part / whole * 100 : double.NaN;
            }
        }

        field = string.Empty;
        return double.NaN;
    }

    // The failures are counted in the field as well.
    private static Attempts Within(params string[] fields) => new(fields, HoldsFailures: true);

    // The field counts only what did not fail, so the failures come on top of it.
    private static Attempts Beside(params string[] fields) => new(fields, HoldsFailures: false);

    private readonly record struct Attempts(string[] Fields, bool HoldsFailures);
}
