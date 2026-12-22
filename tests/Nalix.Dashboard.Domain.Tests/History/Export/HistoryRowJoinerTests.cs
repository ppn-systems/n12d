// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.History.Export;

namespace Nalix.Dashboard.Domain.Tests.History.Export;

/// <summary>
/// Tests for HistoryRowJoiner.
/// </summary>
public sealed class HistoryRowJoinerTests
{
    private readonly List<(long Time, double[] Values)> _rows = [];

    [Fact]
    public void AddSample_OverlappingPieces_WritesEachTimeOnce()
    {
        HistoryRowJoiner joiner = JOINER(0, false);
        HistoryBlock first = BLOCK(0, 10, 1, 2);
        HistoryBlock second = BLOCK(10, 10, 2, double.NaN, 3);
        bool[] taken = [joiner.AddSample(first, 0), joiner.AddSample(first, 1), joiner.AddSample(second, 0), joiner.AddSample(second, 1), joiner.AddSample(second, 2)];

        Assert.Equal([true, true, false, false, true], taken);
        Assert.Equal([5L, 15L, 35L], _rows.Select(static r => r.Time));
    }

    [Fact]
    public void AddSample_Folded_HasTheTrueMinimum_AndKeepsTheGridOverAGap()
    {
        HistoryRowJoiner joiner = JOINER(20, true);
        HistoryBlock block = BLOCK(0, 10, 4, 2, double.NaN, double.NaN, 7, 9);
        for (int b = 0; b < block.Count; b++)
        {
            _ = joiner.AddSample(block, b);
        }

        joiner.Finish();

        Assert.Equal([0L, 20L, 40L], _rows.Select(static r => r.Time));
        Assert.Equal([3, 2, 4], _rows[0].Values);
        Assert.All(_rows[1].Values, static v => Assert.True(double.IsNaN(v)));
        Assert.Equal([8, 7, 9], _rows[2].Values);
    }

    private static HistoryBlock BLOCK(long from, long step, params double[] values) => new(from, step, [values], [values]);

    private HistoryRowJoiner JOINER(long step, bool minimum)
        => new(new HistoryExportRequest(["m"], 0, 1000, step, minimum, HistoryFileFormat.CsvWide), 0, (time, values) => _rows.Add((time, [.. values])));
}
