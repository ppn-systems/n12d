// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.History.Export;

/// <summary>
/// How to split many metrics over requests so that the fewest are needed for a stretch of time.
/// </summary>
/// <param name="Groups">The metrics asked for together.</param>
/// <param name="Points">The buckets one answer holds for the largest group.</param>
public sealed record HistoryPieces(IReadOnlyList<IReadOnlyList<string>> Groups, int Points)
{
    /// <summary>Splits metrics into groups.</summary>
    /// <param name="metrics">The metric paths.</param>
    /// <param name="budget">The payload budget of the server.</param>
    /// <returns>The pieces; no groups for no metrics.</returns>
    public static HistoryPieces For(IReadOnlyList<string> metrics, int budget)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        if (metrics.Count == 0)
        {
            return new HistoryPieces([], HistoryPayload.MaxPoints);
        }

        int longest = metrics.Max(static m => HistoryPayload.NameBytes([m]));
        int bestSize = 1;
        int bestPoints = 1;
        double best = double.PositiveInfinity;

        // From large groups to small ones: of two equal splits the one with shorter pieces keeps less in memory.
        for (int count = (metrics.Count + HistoryPayload.MaxMetrics - 1) / HistoryPayload.MaxMetrics; count <= metrics.Count; count++)
        {
            int size = (metrics.Count + count - 1) / count;
            int points = HistoryPayload.FitPoints(size, longest * size, budget);
            double cost = (double)count / points;
            if (cost < best * 0.999)
            {
                (best, bestSize, bestPoints) = (cost, size, points);
            }
        }

        return new HistoryPieces([.. metrics.Chunk(bestSize)], bestPoints);
    }
}
