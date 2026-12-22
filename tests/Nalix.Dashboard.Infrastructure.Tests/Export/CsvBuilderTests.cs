// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text;
using Nalix.Dashboard.Infrastructure.Export;

namespace Nalix.Dashboard.Infrastructure.Tests.Export;

/// <summary>
/// Tests for <see cref="CsvBuilder"/>.
/// </summary>
public sealed class CsvBuilderTests
{
    [Fact]
    public void AddRow_OneRow_WritesHeaderAndRowInOrder()
    {
        CsvBuilder builder = new(["cpu", "memory"]);
        builder.AddRow(0L, [1.5, 2.0]);

        Assert.Equal("timestamp_utc,cpu,memory\n1970-01-01T00:00:00.000Z,1.5,2\n", Text(builder));
        Assert.Equal(1, builder.RowCount);
    }

    [Fact]
    public void ToUtf8_HeaderWithSpecialCharacters_QuotesCells()
    {
        CsvBuilder builder = new(["a,b", "say \"hi\"", "line\nbreak"]);

        Assert.Equal("timestamp_utc,\"a,b\",\"say \"\"hi\"\"\",\"line\nbreak\"\n", Text(builder));
    }

    [Fact]
    public void AddRow_NaNValue_WritesEmptyCell()
    {
        CsvBuilder builder = new(["a", "b", "c"]);
        builder.AddRow(0L, [double.NaN, 2.5, double.NaN]);

        Assert.Equal("timestamp_utc,a,b,c\n1970-01-01T00:00:00.000Z,,2.5,\n", Text(builder));
    }

    [Fact]
    public void AddRow_UnixTimestamp_WritesIsoUtcWithMilliseconds()
    {
        long unixMs = new DateTimeOffset(2026, 10, 27, 1, 2, 3, 456, TimeSpan.Zero).ToUnixTimeMilliseconds();
        CsvBuilder builder = new(["v"]);
        builder.AddRow(unixMs, [1.0]);

        string text = Text(builder);
        Assert.True(text.EndsWith("2026-10-27T01:02:03.456Z,1\n", StringComparison.Ordinal), $"unexpected row: {text}");
    }

    [Fact]
    public void AddRow_ColumnCountMismatch_ThrowsArgumentException()
    {
        CsvBuilder builder = new(["a", "b"]);
        Assert.ThrowsAny<ArgumentException>(() => builder.AddRow(0L, [1.0]));
        Assert.ThrowsAny<ArgumentException>(() => builder.AddRow(0L, [1.0, 2.0, 3.0]));
        Assert.Equal(0, builder.RowCount);
    }

    [Fact]
    public void ToUtf8_AnyRows_HasNoByteOrderMark()
    {
        CsvBuilder builder = new(["a"]);
        byte[] bytes = builder.ToUtf8();

        Assert.True(bytes.Length > 0 && bytes[0] == (byte)'t', "output must start with the header, not a BOM");
    }

    [Fact]
    public void ToUtf8_EmptyBuilder_WritesHeaderOnly()
    {
        CsvBuilder builder = new(["a"]);

        Assert.Equal("timestamp_utc,a\n", Text(builder));
        Assert.Equal(0, builder.RowCount);
    }

    private static string Text(CsvBuilder builder)
    {
        return Encoding.UTF8.GetString(builder.ToUtf8());
    }
}
