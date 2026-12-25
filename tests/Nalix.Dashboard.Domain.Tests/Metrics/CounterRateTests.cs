// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.TestKit;

namespace Nalix.Dashboard.Domain.Tests.Metrics;

/// <summary>
/// Tests for <see cref="CounterRate"/>, <see cref="Counters"/> and the gaps of <see cref="MetricHistory"/>.
/// </summary>
public sealed class CounterRateTests
{
    private const string Path = "Sessions.TotalStoresAttempted";
    private const double Fortnight = 14 * 86_400_000.0;

    private readonly MetricHistory _history = new(200);

    [Fact]
    public void FastCounter_IsReadOverTenSeconds()
    {
        Feed(0, 30, static i => 25_000_000 + (i * 20));
        CounterRate rate = _history.Rate(Path)!;
        Assert.False(rate.IsSlow, "about 20 a second since the start");
        Assert.Equal(29, rate.PerSecond.Count);
        Assert.Equal(20, rate.PerSecond.Latest, 1e-9);
        Assert.Equal(25_000_580, rate.Total, 0);
    }

    [Fact]
    public void SlowCounter_IsReadOverAMinute()
    {
        // One every 15 seconds: four a minute, never 60 and never none.
        Feed(0, 180, static i => 77_819 + (i / 15));
        CounterRate rate = _history.Rate(Path)!;
        Assert.True(rate.IsSlow, "about 4 a minute since the start");
        Assert.All(rate.PerSecond.Values.Skip(60), static v => Assert.Equal(4, v * 60, 0.1));
        Assert.Equal(15_000, rate.PerSecond.Times[0] - _history.Get(Path)!.Times[0]);
    }

    [Fact]
    public void Update_IsTheSameLateOrAtEverySample()
    {
        MetricHistory asked = new(200);
        for (int i = 0; i < 500; i++)
        {
            string json = Json(77_819 + (i * i / 900));
            asked.Record(ReportFixtures.Snapshot(i * 1000L, json), 1000);
            _history.Record(ReportFixtures.Snapshot(i * 1000L, json), 1000);
            _ = asked.Rate(Path);
        }

        Assert.Equal(asked.Rate(Path)!.PerSecond.Tail(100), _history.Rate(Path)!.PerSecond.Tail(100));
    }

    [Fact]
    public void Restart_StartsAfresh()
    {
        Feed(0, 20, static i => 25_000_000 + (i * 20));
        Feed(20, 20, static i => (i - 20) * 5);
        MetricSeries rate = _history.Rate(Path)!.PerSecond;
        Assert.All(rate.Values, static v => Assert.True(v is >= 0 and <= 20, "never negative"));
        Assert.Single(rate.BreaksSince(0));
        Assert.Equal(5, rate.Latest, 1e-9);
    }

    [Fact]
    public void Gap_IsRememberedAndNotAveragedOver()
    {
        Feed(0, 20, static i => 25_000_000 + (i * 20));
        Feed(500, 5, static i => 26_000_000 + (i * 20));
        MetricSeries total = _history.Get(Path)!;
        Assert.Equal([20], total.BreaksSince(0));
        Assert.Equal([10], total.BreaksSince(10_000));
        Assert.Empty(total.BreaksSince(500_000));
        Assert.All(_history.Rate(Path)!.PerSecond.Values, static v => Assert.Equal(20, v, 1e-9));
        Assert.Equal([19], _history.Rate(Path)!.PerSecond.BreaksSince(0));
    }

    [Theory]
    [InlineData(1000, 12.5, 3000, false)]
    [InlineData(1000, 12.5, 4500, true)]
    [InlineData(250, 2000, 6000, false)]
    [InlineData(60_000, 12.5, 120_000, false)]
    [InlineData(60_000, 12.5, 240_000, true)]
    public void Gap_IsClearlyLongerThanTheInterval(double intervalMs, double roundTripMs, long pauseMs, bool expected)
    {
        _history.Record(ReportFixtures.Snapshot(0, Json(1)), intervalMs);
        _history.Record(ReportFixtures.Snapshot(pauseMs, Json(1)) with { RoundTripMs = roundTripMs }, intervalMs);
        Assert.Equal(expected, _history.Get(Path)!.BreaksSince(0).Length == 1);
    }

    [Fact]
    public void Breaks_LeaveWithTheirSamples()
    {
        MetricSeries series = new("m", 5);
        for (int i = 0; i < 12; i++)
        {
            series.Add(i, i, resumed: i % 4 == 0);
        }

        // Kept: 7 8 9 10 11, with a gap before 8.
        Assert.Equal([1], series.BreaksSince(0));
        Assert.Empty(series.BreaksSince(8));
    }

    [Fact]
    public void Counters_AreKnownByMeaningNotByName()
    {
        Assert.True(Counters.Contains("ObjectPools.Pools[Some.Type].Gets"), "a table row");
        Assert.True(Counters.Contains("Listeners.TCP.Metrics.TotalAccepted"), "nested");
        Assert.False(Counters.Contains("Dispatch.TotalPackets"), "a queue");
        Assert.False(Counters.Contains("TokenBucketLimiter.HardBlockedCount"), "blocked right now");
        Assert.False(Counters.Contains("Connections.TotalConnections"), "open right now");
        Assert.Null(_history.Rate("Dispatch.TotalPackets"));
    }

    [Theory]
    [InlineData("Dispatch.PipelineMetrics.HandlerErrors")]
    [InlineData("Dispatch.PipelineMetrics.Timeouts")]
    [InlineData("Dispatch.PipelineMetrics.Denied")]
    [InlineData("Dispatch.Handlers[Chat.Send].TotalTimeMs")]
    [InlineData("Protocols.TCP.TotalMessagesSent")]
    [InlineData("Sessions.Store.TotalEvicted")]
    [InlineData("Sessions.Store.TotalReplaced")]
    [InlineData("Sessions.Store.TotalDiscarded")]
    public void Counters_HaveTheNewTotalsOfTheServer(string path) => Assert.True(Counters.Contains(path), path);

    [Fact]
    public void CounterOfTime_IsReadPerSecondHoweverSlow()
    {
        for (int i = 0; i < 2; i++)
        {
            _history.Record(ReportFixtures.Snapshot(i * 1000L, "{\"Process\":{\"UptimeMs\":1209600000,\"CpuTimeMs\":" + (i * 500) + ",\"GcTotalPauseMs\":" + i + "}}"), 1000);
        }

        Assert.Equal(500, _history.Rate("Process.CpuTimeMs")!.PerSecond.Latest, 1e-9);
        Assert.False(_history.Rate("Process.GcTotalPauseMs")!.IsSlow, "a time is never read per minute");
    }

    [Fact]
    public void Counters_LeaveOutTheSumsOverOpenSessions()
    {
        Assert.True(Counters.Contains("Listeners.DATAGRAM.Metrics.DatagramsReceived"), "counted by the listener");
        Assert.False(Counters.Contains("Listeners.DATAGRAM.Engines.DatagramsReceived"), "falls when a session closes");
        Assert.False(Counters.Contains("Listeners.DATAGRAM.Engines.DatagramsSent"), "falls when a session closes");
    }

    private void Feed(int from, int count, Func<int, long> total)
    {
        for (int i = from; i < from + count; i++)
        {
            _history.Record(ReportFixtures.Snapshot(i * 1000L, Json(total(i))), 1000);
        }
    }

    private static string Json(long total)
        => string.Create(CultureInfo.InvariantCulture, $$$"""{"Process":{"UptimeMs":{{{Fortnight}}}},"Sessions":{"TotalStoresAttempted":{{{total}}}}}""");
}
