// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Recording;

/// <summary>
/// A read-only view of a recording: one row per sample, one column per metric, sorted by path.
/// </summary>
public sealed class RecordingTable
{
    private readonly int[] _source;
    private readonly IReadOnlyList<RecordedSample> _samples;

    internal RecordingTable(string[] columns, int[] source, IReadOnlyList<RecordedSample> samples)
    {
        Columns = columns;
        _source = source;
        _samples = samples;
    }

    /// <summary>Gets the metric paths.</summary>
    public IReadOnlyList<string> Columns { get; }

    /// <summary>Gets the number of rows.</summary>
    public int RowCount => _samples.Count;

    /// <summary>
    /// Copies one row, in <see cref="Columns"/> order. Metrics not sampled in that row are NaN.
    /// </summary>
    /// <param name="row">The row index.</param>
    /// <param name="values">Receives the values; must hold one item per column.</param>
    /// <returns>The sample time, Unix milliseconds.</returns>
    public long CopyRow(int row, Span<double> values)
    {
        RecordedSample sample = _samples[row];
        for (int i = 0; i < _source.Length; i++)
        {
            values[i] = _source[i] < sample.Values.Length ? sample.Values[_source[i]] : double.NaN;
        }

        return sample.Time;
    }
}

/// <summary>The values captured by one sample, in column discovery order.</summary>
internal readonly record struct RecordedSample(long Time, double[] Values);
