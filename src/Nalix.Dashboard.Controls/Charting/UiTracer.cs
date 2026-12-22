// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Controls.Charting;

/// <summary>
/// Turns samples into SVG path data on a <see cref="Size"/> × <see cref="Size"/> view box.
/// </summary>
/// <remarks>
/// Coordinates are written as integers by hand. The interpreter that runs Blazor WebAssembly spends most of a
/// chart's cost in general-purpose number formatting, and a unit here is at most half a pixel on a real screen.
/// </remarks>
public sealed class UiTracer
{
    /// <summary>The side of the view box the points are written for.</summary>
    public const int Size = 2000;

    // "2000 2000 " is the longest point. Each run adds its letters, the two corners of the area and, at a gap, the
    // samples on both sides of it.
    private const int CharsPerPoint = 10;
    private const int PointsPerRun = 6;

    private readonly List<int> _picked = [];
    private char[] _buffer = [];
    private char[] _area = [];
    private int _length;
    private int _areaLength;
    private int _runStart;
    private int _runPoints;
    private int _runX;
    private int _x;
    private int _y;

    /// <summary>
    /// Traces one series.
    /// </summary>
    /// <param name="times">The sample times, ascending.</param>
    /// <param name="values">The sample values, parallel to <paramref name="times"/>; non-finite ones are skipped.</param>
    /// <param name="start">The time at the left edge.</param>
    /// <param name="end">The time at the right edge.</param>
    /// <param name="axis">The value range.</param>
    /// <param name="maxPoints">The most points to draw, not counting those beside a gap.</param>
    /// <param name="breaks">The index of each sample that follows a gap, ascending. Nothing is drawn across a gap.</param>
    /// <returns>The path of the line and of the area under it; empty when there is nothing to draw.</returns>
    public (string Line, string Area) Trace(
        ReadOnlySpan<long> times, ReadOnlySpan<double> values, long start, long end, UiAxis axis, int maxPoints, ReadOnlySpan<int> breaks = default)
    {
        UiDecimator.Pick(values[..Math.Min(times.Length, values.Length)], maxPoints, _picked);
        if (_picked.Count == 0)
        {
            return (string.Empty, string.Empty);
        }

        int capacity = (_picked.Count + ((breaks.Length + 1) * PointsPerRun)) * CharsPerPoint;
        if (_buffer.Length < capacity)
        {
            _buffer = new char[capacity];
            _area = new char[capacity];
        }

        _length = 0;
        _areaLength = 0;
        _runPoints = 0;
        double scaleX = end > start ? (double)Size / (end - start) : 0;
        double scaleY = Size / axis.Span;
        int previous = -1;
        int next = 0;
        for (int n = 0; n <= _picked.Count; n++)
        {
            int i = n < _picked.Count ? _picked[n] : values.Length;
            while (next < breaks.Length && breaks[next] <= i)
            {
                // The samples beside the gap show where measuring stopped and went on, so they are drawn in any case.
                int resumed = breaks[next++];
                int last = Math.Min(resumed, values.Length) - 1;
                while (last > previous && !double.IsFinite(values[last]))
                {
                    last--;
                }

                if (last > previous)
                {
                    ADD(times[last], values[last]);
                }

                END_RUN();
                previous = Math.Max(previous, last);
                if (resumed < i && double.IsFinite(values[resumed]))
                {
                    ADD(times[resumed], values[resumed]);
                    previous = resumed;
                }
            }

            if (n < _picked.Count && i > previous)
            {
                // Nearly every point comes through here, so it is written out instead of called.
                _x = scaleX > 0 ? (int)((times[i] - start) * scaleX) : Size / 2;
                _y = (int)((axis.High - values[i]) * scaleY);
                if (_runPoints++ == 0)
                {
                    BEGIN_RUN();
                }

                NUMBER(_x);
                NUMBER(_y);
                previous = i;
            }
        }

        END_RUN();

        // The trailing space is dropped.
        return (new string(_buffer, 0, _length - 1), new string(_area, 0, _areaLength));

        void ADD(long time, double value)
        {
            _x = scaleX > 0 ? (int)((time - start) * scaleX) : Size / 2;
            _y = (int)((axis.High - value) * scaleY);
            if (_runPoints++ == 0)
            {
                BEGIN_RUN();
            }

            POINT(_x, _y);
        }
    }

    private void BEGIN_RUN()
    {
        _runStart = _length;
        _runX = _x;
        _buffer[_length++] = 'M';
    }

    // One sample between two gaps is a dot: a line of no length, which its round ends make visible.
    private void END_RUN()
    {
        if (_runPoints == 1)
        {
            POINT(_x, _y);
        }
        else if (_runPoints > 1)
        {
            int length = _length;
            POINT(_x, Size);
            POINT(_runX, Size);
            _buffer[_length - 1] = 'Z';
            int copied = _length - _runStart;
            Array.Copy(_buffer, _runStart, _area, _areaLength, copied);
            _areaLength += copied;
            _length = length;
        }

        _runPoints = 0;
    }

    private void POINT(int x, int y)
    {
        NUMBER(x);
        NUMBER(y);
    }

    private void NUMBER(int value)
    {
        int rest = Math.Clamp(value, 0, Size);
        int digits = rest >= 1000 ? 4 : rest >= 100 ? 3 : rest >= 10 ? 2 : 1;
        for (int i = _length + digits - 1; i >= _length; i--)
        {
            int next = rest / 10;
            _buffer[i] = (char)('0' + rest - (next * 10));
            rest = next;
        }

        _length += digits;
        _buffer[_length++] = ' ';
    }
}
