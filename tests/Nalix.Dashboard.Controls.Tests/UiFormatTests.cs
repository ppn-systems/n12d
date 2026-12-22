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
    public void Moment_HasTheDateUnlessTheWholeRangeIsToday()
    {
        long today = new DateTimeOffset(DateTime.Today).ToUnixTimeMilliseconds();
        const long Hour = 3_600_000;
        Assert.Equal("01:00:00", UiFormat.Moment(today + Hour, today, today + (2 * Hour)));

        long day = new DateTimeOffset(new DateTime(2026, 3, 4, 0, 0, 0, DateTimeKind.Local)).ToUnixTimeMilliseconds();
        Assert.Equal("2026-03-04 05:00", UiFormat.Moment(day + (5 * Hour), day, day + (24 * Hour)));
        Assert.Equal("2026-03-04 00:00:01", UiFormat.Moment(day + 1000, day, day + 60_000));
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
}
