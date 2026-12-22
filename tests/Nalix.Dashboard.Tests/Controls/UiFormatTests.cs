// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Controls;
using Nalix.Dashboard.Tests.TestSupport;

namespace Nalix.Dashboard.Tests.Controls;

/// <summary>
/// Tests for <see cref="UiFormat"/>.
/// </summary>
public sealed class UiFormatTests
{
    [Test]
    public void Auto_ByteRates_UseBinaryUnits()
    {
        Check.Equal("1.5 KiB/s", UiFormat.Auto("AllocationBytesPerSecond", 1536));
        Check.Equal("2.0 MiB/s", UiFormat.Auto("ThroughputMBps", 2));
    }

    [Test]
    public void Auto_HitAndRejectionRates_ArePercentages()
    {
        Check.Equal("98.2%", UiFormat.Auto("CacheHitRate", 98.16));
        Check.Equal("5.0%", UiFormat.Auto("RejectionRate", 5));
        Check.Equal("41.98", UiFormat.Auto("CreationRate", 41.98));
    }

    [Test]
    public void Auto_Port_HasNoThousandsSeparator() => Check.Equal("57207", UiFormat.Auto("Port", 57207));

    [Test]
    public void Auto_Ticks_OnlyDatesBecomeTimestamps()
    {
        DateTime local = new(2026, 12, 22, 14, 2, 44, DateTimeKind.Local);
        Check.Equal("2026-12-22 14:02:44", UiFormat.Auto("LastHealthCheckTicks", local.ToUniversalTime().Ticks));
        Check.Equal("1,200", UiFormat.Auto("DriftTicks", 1200));
    }

    [Test]
    public void Text_OnlyIsoTimestampsAreReformatted()
    {
        string iso = new DateTime(2026, 12, 22, 14, 2, 44, DateTimeKind.Local).ToUniversalTime().ToString("O");
        Check.Equal("2026-12-22 14:02:44", UiFormat.Text(iso));
        Check.Equal("00:05:00", UiFormat.Text("00:05:00"));
        Check.Equal("Nalix.Hosting.Protocols.DefaultProtocol", UiFormat.Text("Nalix.Hosting.Protocols.DefaultProtocol"));
        Check.Equal(UiFormat.Dash, UiFormat.Text(null));
    }
}
