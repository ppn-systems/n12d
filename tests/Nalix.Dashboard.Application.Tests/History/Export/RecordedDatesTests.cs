// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.History.Export;
using Nalix.Dashboard.Domain.History;

namespace Nalix.Dashboard.Application.Tests.History.Export;

/// <summary>
/// Tests for RecordedDates.
/// </summary>
public sealed class RecordedDatesTests
{
    private static readonly TimeZoneInfo s_east = TimeZoneInfo.CreateCustomTimeZone("east", TimeSpan.FromHours(7), "east", "east");

    [Fact]
    public void Of_UtcDays_AreTheLocalDatesTheyTouch()
    {
        long start = new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
        HistoryCatalog catalog = new(10_000, [new HistoryDay(new DateOnly(2026, 12, 20), start, start + 86_390_000, 8640, 1)], ["m"]);

        Assert.Equal([new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 21)], RecordedDates.Of(catalog, s_east));
        Assert.Equal([new DateOnly(2026, 12, 20)], RecordedDates.Of(catalog, TimeZoneInfo.Utc));
    }

    [Fact]
    public void Start_IsLocalMidnight()
        => Assert.Equal(new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.FromHours(7)).ToUnixTimeMilliseconds(), RecordedDates.Start(new DateOnly(2026, 12, 20), s_east));

    [Fact]
    public void Start_ClockSetForwardAtMidnight_IsTheFirstMomentThatExists()
    {
        TimeZoneInfo.TransitionTime spring = TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 0, 0, 0), 3, 10);
        TimeZoneInfo.TransitionTime autumn = TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 0, 0, 0), 10, 10);
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("dst", TimeSpan.Zero, "dst", "dst", "dst",
            [TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(DateTime.MinValue.Date, DateTime.MaxValue.Date, TimeSpan.FromHours(1), spring, autumn)]);

        Assert.Equal(new DateTimeOffset(2026, 3, 10, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds(), RecordedDates.Start(new DateOnly(2026, 3, 10), zone));
    }
}
