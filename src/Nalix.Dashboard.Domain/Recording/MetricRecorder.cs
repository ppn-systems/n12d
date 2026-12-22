// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Metrics;

namespace Nalix.Dashboard.Domain.Recording;

/// <summary>
/// Captures every metric value of every sample while recording.
/// </summary>
/// <remarks>
/// Columns are discovered as metrics appear; rows recorded before a column existed export it as empty.
/// </remarks>
public sealed class MetricRecorder
{
    /// <summary>The maximum rows kept (10 hours at one sample per second).</summary>
    public const int MaxRows = 36_000;

    private readonly Dictionary<string, int> _columns = new(StringComparer.Ordinal);
    private readonly List<string> _columnNames = [];
    private readonly List<RecordedSample> _rows = [];

    /// <summary>Gets a value indicating whether samples are being captured.</summary>
    public bool IsRecording { get; private set; }

    /// <summary>Gets when the current or last recording started.</summary>
    public DateTimeOffset? StartedAt { get; private set; }

    /// <summary>Gets the number of captured rows.</summary>
    public int RowCount => _rows.Count;

    /// <summary>Gets the number of captured columns.</summary>
    public int ColumnCount => _columnNames.Count;

    /// <summary>Starts a new recording, discarding the previous one.</summary>
    public void Start()
    {
        Clear();
        IsRecording = true;
        StartedAt = DateTimeOffset.Now;
    }

    /// <summary>Stops capturing; captured rows stay available for export.</summary>
    public void Stop() => IsRecording = false;

    /// <summary>Discards all captured rows and columns.</summary>
    public void Clear()
    {
        _columns.Clear();
        _columnNames.Clear();
        _rows.Clear();
        StartedAt = null;
    }

    /// <summary>
    /// Captures the values sampled at <paramref name="time"/> from <paramref name="history"/>.
    /// </summary>
    /// <param name="history">The metric history that has just recorded the sample.</param>
    /// <param name="time">The sample time.</param>
    public void Capture(MetricHistory history, long time)
    {
        ArgumentNullException.ThrowIfNull(history);
        if (!IsRecording)
        {
            return;
        }

        if (_rows.Count >= MaxRows)
        {
            Stop();
            return;
        }

        foreach (MetricSeries series in history.Series.Values)
        {
            if (series.LatestTime == time && !_columns.ContainsKey(series.Path))
            {
                _columns.Add(series.Path, _columnNames.Count);
                _columnNames.Add(series.Path);
            }
        }

        double[] row = new double[_columnNames.Count];
        Array.Fill(row, double.NaN);
        foreach (MetricSeries series in history.Series.Values)
        {
            if (series.LatestTime == time && _columns.TryGetValue(series.Path, out int column))
            {
                row[column] = series.Latest;
            }
        }

        _rows.Add(new RecordedSample(time, row));
    }

    /// <summary>
    /// Gets the captured rows with columns sorted by path.
    /// </summary>
    /// <returns>The table.</returns>
    public RecordingTable ToTable()
    {
        string[] sorted = [.. _columnNames];
        Array.Sort(sorted, StringComparer.Ordinal);
        return new RecordingTable(sorted, Array.ConvertAll(sorted, name => _columns[name]), _rows);
    }
}
