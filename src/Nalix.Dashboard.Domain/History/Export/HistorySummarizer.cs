// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.History.Export;

/// <summary>
/// Sums up every metric of an export while it runs.
/// </summary>
/// <param name="metrics">The metric paths, in the order of the pieces.</param>
/// <param name="numbers">About how many numbers each metric will have.</param>
public sealed class HistorySummarizer(IReadOnlyList<string> metrics, long numbers)
{
    private readonly MetricSummarizer[] _metrics = [.. metrics.Select(m => new MetricSummarizer(m, numbers))];

    /// <summary>Adds one bucket of every metric.</summary>
    /// <param name="block">The piece it is in.</param>
    /// <param name="bucket">Its place there.</param>
    public void Add(HistoryBlock block, int bucket)
    {
        ArgumentNullException.ThrowIfNull(block);
        for (int m = 0; m < _metrics.Length; m++)
        {
            _metrics[m].Add(block.Average[m][bucket], block.Maximum[m][bucket]);
        }
    }

    /// <summary>Sums up what was added.</summary>
    /// <returns>One summary per metric.</returns>
    public IReadOnlyList<MetricSummary> ToSummary() => [.. _metrics.Select(static m => m.ToSummary())];
}
