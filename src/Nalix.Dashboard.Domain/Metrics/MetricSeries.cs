// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Collections;

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// A fixed-capacity ring buffer of timestamped samples for one metric.
/// </summary>
/// <remarks>
/// <see cref="Values"/> and <see cref="Times"/> are allocation-free live views in chronological order,
/// so charts can bind to them directly on every render.
/// </remarks>
public sealed class MetricSeries
{
    private readonly long[] _times;
    private readonly double[] _values;
    private int _start;

    /// <summary>
    /// Initializes a new instance of the <see cref="MetricSeries"/> class.
    /// </summary>
    /// <param name="path">The metric path.</param>
    /// <param name="capacity">The number of samples kept.</param>
    public MetricSeries(string path, int capacity)
        : this(path, isItem: false, capacity)
    {
    }

    internal MetricSeries(string path, bool isItem, int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 2);
        Path = path;
        IsItem = isItem;
        _times = new long[capacity];
        _values = new double[capacity];
        Values = new View<double>(this, _values);
        Times = new View<long>(this, _times);
    }

    /// <summary>Gets the metric path, e.g. <c>Process.WorkingSetBytes</c>.</summary>
    public string Path { get; }

    /// <summary>Gets a value indicating whether the metric belongs to an item of a list.</summary>
    internal bool IsItem { get; }

    /// <summary>Gets the number of samples held.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the capacity.</summary>
    public int Capacity => _values.Length;

    /// <summary>Gets the values, oldest first.</summary>
    public IReadOnlyList<double> Values { get; }

    /// <summary>Gets the Unix-millisecond times, oldest first.</summary>
    public IReadOnlyList<long> Times { get; }

    /// <summary>Gets the most recent value, or NaN when empty.</summary>
    public double Latest => Count == 0 ? double.NaN : _values[INDEX(Count - 1)];

    /// <summary>Gets the time of the most recent value, or 0 when empty.</summary>
    public long LatestTime => Count == 0 ? 0 : _times[INDEX(Count - 1)];

    /// <summary>
    /// Appends a sample, overwriting the oldest when full.
    /// </summary>
    /// <param name="time">The Unix-millisecond time.</param>
    /// <param name="value">The value.</param>
    public void Add(long time, double value)
    {
        if (Count < _values.Length)
        {
            int index = INDEX(Count);
            _times[index] = time;
            _values[index] = value;
            Count++;
            return;
        }

        _times[_start] = time;
        _values[_start] = value;
        _start = (_start + 1) % _values.Length;
    }

    /// <summary>
    /// Copies samples into spans, oldest first.
    /// </summary>
    /// <param name="times">Receives times; must hold <see cref="Count"/> items.</param>
    /// <param name="values">Receives values; must hold <see cref="Count"/> items.</param>
    public void CopyTo(Span<long> times, Span<double> values)
    {
        COPY(_times, 0, times[..Count]);
        COPY(_values, 0, values[..Count]);
    }

    /// <summary>Copies the most recent values.</summary>
    /// <param name="count">The most values to copy.</param>
    /// <returns>The values, oldest first.</returns>
    public double[] Tail(int count)
    {
        double[] tail = new double[Math.Min(count, Count)];
        COPY(_values, Count - tail.Length, tail);
        return tail;
    }

    /// <summary>Copies the samples taken at or after a time.</summary>
    /// <param name="time">The earliest time, Unix milliseconds.</param>
    /// <returns>Times and values, oldest first.</returns>
    public (long[] Times, double[] Values) Since(long time)
    {
        // Times are ascending, so the first one to keep is found by bisection.
        int low = 0;
        int high = Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (_times[INDEX(middle)] < time)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        long[] times = new long[Count - low];
        double[] values = new double[times.Length];
        COPY(_times, low, times);
        COPY(_values, low, values);
        return (times, values);
    }

    // The ring holds at most two contiguous runs, so copying never needs a per-item index.
    private void COPY<T>(T[] ring, int offset, Span<T> destination)
    {
        if (destination.IsEmpty)
        {
            return;
        }

        int first = INDEX(offset);
        int run = Math.Min(destination.Length, ring.Length - first);
        ring.AsSpan(first, run).CopyTo(destination);
        ring.AsSpan(0, destination.Length - run).CopyTo(destination[run..]);
    }

    private int INDEX(int offset) => (_start + offset) % _values.Length;

    private sealed class View<T>(MetricSeries owner, T[] buffer) : IReadOnlyList<T>
    {
        public int Count => owner.Count;

        public T this[int index]
        {
            get
            {
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)owner.Count, nameof(index));
                return buffer[owner.INDEX(index)];
            }
        }

        public IEnumerator<T> GetEnumerator()
        {
            for (int i = 0; i < owner.Count; i++)
            {
                yield return buffer[owner.INDEX(i)];
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
