// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Buffers;
using System.Globalization;
using System.Text;

namespace Nalix.Dashboard.Infrastructure.Export;

/// <summary>
/// Collects text and numbers as UTF-8 until they are taken away.
/// </summary>
internal sealed class Utf8Writer
{
    private const int LongestNumber = 32;

    // Beyond this a double skips whole numbers.
    private const double LargestWhole = 1e15;

    private readonly ArrayBufferWriter<byte> _buffer = new(64 * 1024);

    /// <summary>Gets the bytes collected.</summary>
    public ReadOnlyMemory<byte> Written => _buffer.WrittenMemory;

    /// <summary>Forgets the bytes but keeps their memory for the next ones.</summary>
    public void Clear() => _buffer.ResetWrittenCount();

    /// <summary>Adds bytes.</summary>
    /// <param name="utf8">The bytes.</param>
    public void Write(ReadOnlySpan<byte> utf8) => _buffer.Write(utf8);

    /// <summary>Adds text.</summary>
    /// <param name="text">The text.</param>
    public void Write(string text) => _ = Encoding.UTF8.GetBytes(text, _buffer);

    /// <summary>Adds a number in the shortest form that reads back the same, with a point and without separators.</summary>
    /// <param name="value">The number, which must be finite.</param>
    public void Write(double value)
    {
        Span<byte> span = _buffer.GetSpan(LongestNumber);
        int written;

        // Most metrics count something, and a whole number is several times cheaper to write as one.
        _ = value == Math.Floor(value) && Math.Abs(value) < LargestWhole
            ? ((long)value).TryFormat(span, out written, default, CultureInfo.InvariantCulture)
            : value.TryFormat(span, out written, "R", CultureInfo.InvariantCulture);
        _buffer.Advance(written);
    }

    /// <summary>Adds a local time in ISO 8601 with its offset.</summary>
    /// <param name="time">The time.</param>
    /// <param name="milliseconds">Whether to write milliseconds.</param>
    public void Write(DateTimeOffset time, bool milliseconds)
    {
        Span<byte> span = _buffer.GetSpan(LongestNumber);
        _ = time.TryFormat(span, out int written, milliseconds ? "yyyy-MM-dd'T'HH:mm:ss.fffzzz" : "yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
        _buffer.Advance(written);
    }
}
