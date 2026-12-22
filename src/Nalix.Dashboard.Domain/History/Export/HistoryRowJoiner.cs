// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;

namespace Nalix.Dashboard.Domain.History.Export;

/// <summary>
/// Joins the pieces of an export into rows, in order of time.
/// </summary>
/// <remarks>
/// Times are never made up: a stretch without samples has no rows when every sample is exported, and empty rows on the
/// regular grid of averages.
/// </remarks>
/// <param name="request">What is exported.</param>
/// <param name="offsetMs">The local offset from UTC, so that buckets start on the local clock.</param>
/// <param name="write">Takes a row: its time and its numbers, which are only valid during the call.</param>
public sealed class HistoryRowJoiner(HistoryExportRequest request, long offsetMs, Action<long, double[]> write)
{
    private readonly double[] _row = new double[request.Metrics.Count * request.Stats.Count];
    private readonly double[] _sum = new double[request.Metrics.Count];
    private readonly int[] _count = new int[request.Metrics.Count];
    private readonly double[] _low = new double[request.Metrics.Count];
    private readonly double[] _high = new double[request.Metrics.Count];
    private long _bucket = long.MinValue;
    private long _nextRow = long.MinValue;
    private long _lastTime = long.MinValue;

    /// <summary>Adds a bucket averaged by the server.</summary>
    /// <param name="block">The piece it is in.</param>
    /// <param name="bucket">Its place there.</param>
    public void AddBucket(HistoryBlock block, int bucket)
    {
        ArgumentNullException.ThrowIfNull(block);
        for (int m = 0; m < request.Metrics.Count; m++)
        {
            _row[m * 2] = block.Average[m][bucket];
            _row[(m * 2) + 1] = block.Maximum[m][bucket];
        }

        WRITE_GRID_ROW(block.From + (bucket * block.StepMs));
    }

    /// <summary>Adds a bucket that holds one sample: a row of its own, or a part of the wider bucket it falls into.</summary>
    /// <param name="block">The piece it is in.</param>
    /// <param name="bucket">Its place there.</param>
    /// <returns><see langword="false"/> when it is empty, outside the period or there already.</returns>
    public bool AddSample(HistoryBlock block, int bucket)
    {
        ArgumentNullException.ThrowIfNull(block);
        if (!block.HasData(bucket))
        {
            return false;
        }

        long start = block.From + (bucket * block.StepMs);
        if (!request.EverySample)
        {
            FOLD(block, bucket, HistoryStep.Start(start, request.StepMs, offsetMs));
            return true;
        }

        long middle = start + (block.StepMs / 2);
        if (middle < request.From || middle > request.To || middle <= _lastTime)
        {
            return false;
        }

        for (int m = 0; m < request.Metrics.Count; m++)
        {
            _row[m] = block.Average[m][bucket];
        }

        write(middle, _row);
        _lastTime = middle;
        return true;
    }

    /// <summary>Writes the bucket that is still open.</summary>
    public void Finish()
    {
        if (_bucket == long.MinValue)
        {
            return;
        }

        for (int m = 0; m < request.Metrics.Count; m++)
        {
            bool any = _count[m] > 0;
            _row[m * 3] = any ? ROUND(_sum[m] / _count[m]) : double.NaN;
            _row[(m * 3) + 1] = any ? _low[m] : double.NaN;
            _row[(m * 3) + 2] = any ? _high[m] : double.NaN;
            _sum[m] = 0;
            _count[m] = 0;
        }

        WRITE_GRID_ROW(_bucket);
        _bucket = long.MinValue;
    }

    private void FOLD(HistoryBlock block, int bucket, long wide)
    {
        if (wide != _bucket)
        {
            Finish();
            _bucket = wide;
        }

        for (int m = 0; m < request.Metrics.Count; m++)
        {
            double value = block.Average[m][bucket];
            double highest = block.Maximum[m][bucket];
            if (!double.IsNaN(value))
            {
                _low[m] = _count[m] == 0 ? value : Math.Min(_low[m], value);
                _high[m] = _count[m] == 0 ? highest : Math.Max(_high[m], highest);
                _sum[m] += value;
                _count[m]++;
            }
        }
    }

    // The server keeps numbers with 7 digits; more in an average would only look precise.
    private static double ROUND(double value)
        => double.Parse(((float)value).ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    // Keeps the grid regular: buckets skipped because no day file covers them become empty rows.
    private void WRITE_GRID_ROW(long start)
    {
        if (_nextRow != long.MinValue && _nextRow < start)
        {
            double[] empty = new double[_row.Length];
            Array.Fill(empty, double.NaN);
            for (; _nextRow < start; _nextRow += request.StepMs)
            {
                write(_nextRow, empty);
            }
        }

        write(start, _row);
        _nextRow = start + request.StepMs;
    }
}
