// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Domain.Recording;

/// <summary>
/// Captures every metric value of every sample while recording.
/// </summary>
/// <remarks>
/// Columns are discovered as metrics appear; rows recorded before a column existed export it as empty.
/// The history leaves out the items of long lists, so the recorder reads those from the report itself. Only they can
/// run into <see cref="MaxColumns"/>; <see cref="OmittedCount"/> says how many did.
/// </remarks>
public sealed class MetricRecorder
{
    /// <summary>The maximum rows kept (10 hours at one sample per second).</summary>
    public const int MaxRows = 36_000;

    /// <summary>The number of columns after which further items of long lists are left out.</summary>
    public const int MaxColumns = 4096;

    private readonly MetricPathCache _paths = new(MaxColumns * 4);
    private readonly Dictionary<string, int> _columns = new(StringComparer.Ordinal);
    private readonly List<string> _columnNames = [];
    private readonly List<RecordedSample> _rows = [];
    private double[] _values = [];
    private int _omitted;

    private readonly TimeProvider _time;
    private DateTimeOffset? _stoppedAt;

    /// <summary>Initializes a new instance of the <see cref="MetricRecorder"/> class.</summary>
    /// <param name="time">The clock, the system's by default.</param>
    public MetricRecorder(TimeProvider? time = null) => _time = time ?? TimeProvider.System;

    /// <summary>Gets a value indicating whether samples are being captured.</summary>
    public bool IsRecording { get; private set; }

    /// <summary>Gets when the current or last recording started.</summary>
    public DateTimeOffset? StartedAt { get; private set; }

    /// <summary>Gets how long the current or last recording has lasted, or <see langword="null"/> without one.</summary>
    public TimeSpan? Duration => (_stoppedAt ?? _time.GetUtcNow()) - StartedAt;

    /// <summary>Gets the number of captured rows.</summary>
    public int RowCount => _rows.Count;

    /// <summary>Gets the number of captured columns.</summary>
    public int ColumnCount => _columnNames.Count;

    /// <summary>Gets the most values one sample had to leave out.</summary>
    public int OmittedCount { get; private set; }

    /// <summary>Starts a new recording, discarding the previous one.</summary>
    public void Start()
    {
        Clear();
        IsRecording = true;
        StartedAt = _time.GetLocalNow();
    }

    /// <summary>Stops capturing; captured rows stay available for export.</summary>
    public void Stop()
    {
        if (!IsRecording)
        {
            return;
        }

        IsRecording = false;
        _stoppedAt = _time.GetUtcNow();
        _paths.Clear();
        _values = [];
    }

    /// <summary>Discards all captured rows and columns.</summary>
    public void Clear()
    {
        _columns.Clear();
        _columnNames.Clear();
        _rows.Clear();
        OmittedCount = 0;
        StartedAt = null;
        _stoppedAt = null;
    }

    /// <summary>
    /// Captures every value of <paramref name="snapshot"/> and the metrics derived from it.
    /// </summary>
    /// <param name="history">The metric history that has just recorded the snapshot.</param>
    /// <param name="snapshot">The snapshot.</param>
    public void Capture(MetricHistory history, ObservationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!IsRecording)
        {
            return;
        }

        if (_rows.Count >= MaxRows)
        {
            Stop();
            return;
        }

        _omitted = 0;
        Array.Fill(_values, double.NaN);
        foreach (MetricSeries series in history.Series.Values)
        {
            if (series.LatestTime == snapshot.SampledAt)
            {
                SET(series.Path, series.Latest, isRequired: true);
            }
        }

        foreach (ReportNode section in snapshot.Root.Children)
        {
            WALK(section, section.Name);
        }

        _rows.Add(new RecordedSample(snapshot.SampledAt, _values[.._columnNames.Count]));
        OmittedCount = Math.Max(OmittedCount, _omitted);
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

    private void WALK(ReportNode node, string path)
    {
        if (node.Kind == ReportNodeKind.Number)
        {
            SET(path, node.Number, isRequired: false);
        }
        else if (node.IsContainer)
        {
            bool isArray = node.Kind == ReportNodeKind.Array;
            foreach (ReportNode child in node.Children)
            {
                if (child.IsContainer || child.Kind == ReportNodeKind.Number)
                {
                    WALK(child, isArray ? _paths.Join(path, MetricPaths.ItemKey(child), '[') : _paths.Join(path, child.Name, '.'));
                }
            }
        }
    }

    private void SET(string path, double value, bool isRequired)
    {
        if (!_columns.TryGetValue(path, out int column))
        {
            column = _columnNames.Count;
            if (column >= MaxColumns && !isRequired)
            {
                _omitted++;
                return;
            }

            _columns.Add(path, column);
            _columnNames.Add(path);
            if (column >= _values.Length)
            {
                int length = _values.Length;
                Array.Resize(ref _values, Math.Max(256, length * 2));
                Array.Fill(_values, double.NaN, length, _values.Length - length);
            }
        }

        _values[column] = value;
    }
}
