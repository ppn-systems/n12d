// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Controls.Charting;

/// <summary>
/// Turns samples into SVG <c>points</c> attributes on a <see cref="Size"/> × <see cref="Size"/> view box.
/// </summary>
/// <remarks>
/// Coordinates are written as integers by hand. The interpreter that runs Blazor WebAssembly spends most of a
/// chart's cost in general-purpose number formatting, and a unit here is at most half a pixel on a real screen.
/// </remarks>
public sealed class UiTracer
{
    /// <summary>The side of the view box the points are written for.</summary>
    public const int Size = 2000;

    // "2000 2000 " is the longest point; the area adds two more.
    private const int CharsPerPoint = 10;

    private readonly List<int> _picked = [];
    private char[] _buffer = [];
    private int _length;

    /// <summary>
    /// Traces one series.
    /// </summary>
    /// <param name="times">The sample times, ascending.</param>
    /// <param name="values">The sample values, parallel to <paramref name="times"/>; non-finite ones are skipped.</param>
    /// <param name="start">The time at the left edge.</param>
    /// <param name="end">The time at the right edge.</param>
    /// <param name="axis">The value range.</param>
    /// <param name="maxPoints">The most points to draw.</param>
    /// <returns>The points of the line and of the area under it; empty when there is nothing to draw.</returns>
    public (string Line, string Area) Trace(ReadOnlySpan<long> times, ReadOnlySpan<double> values, long start, long end, UiAxis axis, int maxPoints)
    {
        UiDecimator.Pick(values[..Math.Min(times.Length, values.Length)], maxPoints, _picked);
        if (_picked.Count == 0)
        {
            return (string.Empty, string.Empty);
        }

        int capacity = (_picked.Count + 2) * CharsPerPoint;
        if (_buffer.Length < capacity)
        {
            _buffer = new char[capacity];
        }

        _length = 0;
        double scaleX = end > start ? (double)Size / (end - start) : 0;
        double scaleY = Size / axis.Span;
        int firstX = 0;
        int x = 0;
        for (int n = 0; n < _picked.Count; n++)
        {
            int i = _picked[n];
            x = scaleX > 0 ? (int)((times[i] - start) * scaleX) : Size / 2;
            if (n == 0)
            {
                firstX = x;
            }

            POINT(x, (int)((axis.High - values[i]) * scaleY));
        }

        // The trailing space is dropped from both strings.
        string line = new(_buffer, 0, _length - 1);
        if (_picked.Count < 2)
        {
            return (line, string.Empty);
        }

        POINT(x, Size);
        POINT(firstX, Size);
        return (line, new string(_buffer, 0, _length - 1));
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
