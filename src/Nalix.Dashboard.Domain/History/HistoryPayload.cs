// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text.Json;

namespace Nalix.Dashboard.Domain.History;

/// <summary>
/// How much one history answer can hold: the server lowers the number of buckets until the worst case fits its payload budget.
/// </summary>
/// <remarks>The numbers are those of <c>HistoryQuery</c> in <c>Nalix.Observability</c>.</remarks>
public static class HistoryPayload
{
    /// <summary>The most metrics in one request.</summary>
    public const int MaxMetrics = 32;

    /// <summary>The most buckets in one answer.</summary>
    public const int MaxPoints = 2000;

    /// <summary>The payload budget of a server that did not change it, in bytes.</summary>
    public const int DefaultBudget = 96 * 1024;

    private const int HeaderBytes = 1024;
    private const int BytesPerName = 32;
    private const int BytesPerTime = 15;
    private const int BytesPerValue = 16;

    /// <summary>Gets what the names of some metrics take in an answer.</summary>
    /// <param name="metrics">The metric paths.</param>
    /// <returns>The bytes.</returns>
    public static int NameBytes(IEnumerable<string> metrics)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        return metrics.Sum(static m => JsonEncodedText.Encode(m).EncodedUtf8Bytes.Length + BytesPerName);
    }

    /// <summary>Gets how many buckets the server answers with at most.</summary>
    /// <param name="metricCount">The number of metrics asked for together.</param>
    /// <param name="nameBytes">What their names take.</param>
    /// <param name="budget">The payload budget.</param>
    /// <returns>The number of buckets, at least 2.</returns>
    public static int FitPoints(int metricCount, int nameBytes, int budget)
        => Math.Clamp((budget - HeaderBytes - nameBytes) / PER_BUCKET(metricCount), 2, MaxPoints);

    /// <summary>Gets the budget under which the server answers with exactly so many buckets.</summary>
    /// <param name="points">The number of buckets.</param>
    /// <param name="metricCount">The number of metrics asked for together.</param>
    /// <param name="nameBytes">What their names take.</param>
    /// <returns>The budget in bytes.</returns>
    public static int BudgetFor(int points, int metricCount, int nameBytes)
        => (points * PER_BUCKET(metricCount)) + HeaderBytes + nameBytes;

    private static int PER_BUCKET(int metricCount) => BytesPerTime + (Math.Max(1, metricCount) * 2 * BytesPerValue);
}
