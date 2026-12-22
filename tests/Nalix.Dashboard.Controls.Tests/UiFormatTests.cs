// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.


namespace Nalix.Dashboard.Controls.Tests;

/// <summary>
/// Tests for <see cref="UiFormat"/>.
/// </summary>
public sealed class UiFormatTests
{
    [Fact]
    public void Auto_ByteRates_UseBinaryUnits()
    {
        Assert.Equal("1.5 KiB/s", UiFormat.Auto("AllocationBytesPerSecond", 1536));
        Assert.Equal("2.0 MiB/s", UiFormat.Auto("ThroughputMBps", 2));
    }

    [Fact]
    public void Auto_HitAndRejectionRates_ArePercentages()
    {
        Assert.Equal("98.2%", UiFormat.Auto("CacheHitRate", 98.16));
        Assert.Equal("5.0%", UiFormat.Auto("RejectionRate", 5));
        Assert.Equal("41.98", UiFormat.Auto("CreationRate", 41.98));
    }

    [Fact]
    public void Auto_Port_HasNoThousandsSeparator() => Assert.Equal("57207", UiFormat.Auto("Port", 57207));

    [Fact]
    public void Auto_Ticks_OnlyDatesBecomeTimestamps()
    {
        DateTime local = new(2026, 12, 22, 14, 2, 44, DateTimeKind.Local);
        Assert.Equal("2026-12-22 14:02:44", UiFormat.Auto("LastHealthCheckTicks", local.ToUniversalTime().Ticks));
        Assert.Equal("1,200", UiFormat.Auto("DriftTicks", 1200));
    }

    [Fact]
    public void Text_OnlyIsoTimestampsAreReformatted()
    {
        string iso = new DateTime(2026, 12, 22, 14, 2, 44, DateTimeKind.Local).ToUniversalTime().ToString("O");
        Assert.Equal("2026-12-22 14:02:44", UiFormat.Text(iso));
        Assert.Equal("00:05:00", UiFormat.Text("00:05:00"));
        Assert.Equal("Nalix.Hosting.Protocols.DefaultProtocol", UiFormat.Text("Nalix.Hosting.Protocols.DefaultProtocol"));
        Assert.Equal(UiFormat.Dash, UiFormat.Text(null));
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(-0.0, "0")]
    [InlineData(999, "999")]
    [InlineData(1000, "1,000")]
    [InlineData(-1234567, "-1,234,567")]
    [InlineData(123456789012345, "123,456,789,012,345")]
    [InlineData(1e18, "1,000,000,000,000,000,000")]
    [InlineData(1234.5, "1,234.5")]
    public void Number_GroupsThousands(double value, string expected) => Assert.Equal(expected, UiFormat.Number(value));

    [Theory]
    [InlineData("2026-02-28T23:59:58Z")]
    [InlineData("2026-02-28T23:59:58.1Z")]
    [InlineData("2026-02-28T23:59:58.1234567+00:00")]
    [InlineData("2026-03-01T01:59:58+02:00")]
    public void Text_EveryUtcSpellingIsTheSameTime(string text)
    {
        DateTime local = new DateTime(2026, 2, 28, 23, 59, 58, DateTimeKind.Utc).ToLocalTime();
        Assert.Equal($"{local:yyyy-MM-dd HH:mm:ss}", UiFormat.Text(text));
    }

    [Theory]
    [InlineData("2026-02-30T10:00:00Z")]
    [InlineData("2026-02-20T25:00:00Z")]
    [InlineData("0001-01-01T00:00:00Z")]
    public void Text_ImpossibleTimesStayText(string text) => Assert.Equal(text, UiFormat.Text(text));
}
