// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.History.Export;
using Nalix.Dashboard.Domain.History.Export;

namespace Nalix.Dashboard.Application.Tests.History.Export;

/// <summary>
/// Tests for HistoryFileName.
/// </summary>
public sealed class HistoryFileNameTests
{
    private static readonly TimeZoneInfo s_zone = TimeZoneInfo.CreateCustomTimeZone("+7", TimeSpan.FromHours(7), "+7", "+7");

    [Theory]
    [InlineData("game-01.example.com", "game-01.example.com")]
    [InlineData("Máy chủ / chính: \"A\"", "Máy-chủ-chính-A")]
    [InlineData("../../etc", "etc")]
    [InlineData("***", "server")]
    public void Clean_KeepsWhatFileSystemsAccept(string label, string expected) => Assert.Equal(expected, HistoryFileName.Clean(label));

    [Fact]
    public void Of_SaysServerPeriodAndStep()
    {
        long midnight = new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.FromHours(7)).ToUnixTimeMilliseconds();
        Assert.Equal("nalix-prod-20261216-20261222-10s", HistoryFileName.Of(Info(midnight, midnight + (7 * 86_400_000L) - 1, 0)));
        Assert.Equal("nalix-prod-20261216-1h", HistoryFileName.Of(Info(midnight, midnight + 86_400_000 - 1, 3_600_000)));
        Assert.Equal("nalix-prod-20261216T0100-20261216T0230-5min", HistoryFileName.Of(Info(midnight + 3_600_000, midnight + 9_000_000, 300_000)));
    }

    private static HistoryFileInfo Info(long from, long to, long step)
        => new(new([], from, to, step, false, HistoryFileFormat.CsvWide), "prod", 10_000, s_zone, [], new("", "", "", "", "", "", "", "", "", "", "", "", "", "", []));
}
