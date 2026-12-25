// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.TestKit;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Domain.Tests.Metrics;

/// <summary>
/// Tests for which values of a <see cref="MetricHistory"/> stand for the present.
/// </summary>
public sealed class CurrentValueTests
{
    private const RuntimeObservationTargets Asked = RuntimeObservationTargets.PROCESS | RuntimeObservationTargets.SESSIONS;
    private const string Counter = "Sessions.TotalStoresAttempted";

    private readonly MetricHistory _history = new(100);

    [Theory]
    [InlineData("""{"Sessions":{"Open":null}}""")]
    [InlineData("""{"Sessions":{}}""")]
    [InlineData("""{}""")]
    public void ANumberThatDidNotComeAgain_IsNotCurrentAndStaysInTheSeries(string next)
    {
        Record(1000, """{"Sessions":{"Open":7}}""");
        Assert.Equal(7, _history.Current("Sessions.Open"));

        Record(2000, next);

        Assert.True(double.IsNaN(_history.Current("Sessions.Open")));
        Assert.Equal(7, _history.Get("Sessions.Open")!.Latest);
    }

    [Fact]
    public void ASectionThatWasNotAskedFor_KeepsItsValues()
    {
        Record(1000, """{"Sessions":{"Open":7}}""");

        _history.Record(ReportFixtures.Snapshot(2000, """{"Process":{}}"""), 1000, RuntimeObservationTargets.PROCESS);

        Assert.Equal(7, _history.Current("Sessions.Open"));
    }

    [Fact]
    public void WithoutAMask_TheSectionsFoundAreTheOnesAnsweredFor()
    {
        _history.Record(ReportFixtures.Snapshot(1000, """{"Sessions":{"Open":7}}"""));
        _history.Record(ReportFixtures.Snapshot(2000, """{"Process":{}}"""));

        Assert.Equal(7, _history.Current("Sessions.Open"));
        Assert.Equal(12.5, _history.Current(MetricPaths.RoundTripMs));
    }

    [Fact]
    public void AnItemThatLeftItsList_IsNotCurrent()
    {
        Record(1000, """{"Sessions":{"Items":[{"Type":"A","Open":1},{"Type":"B","Open":2}]}}""");
        Record(2000, """{"Sessions":{"Items":[{"Type":"B","Open":3}]}}""");

        Assert.True(double.IsNaN(_history.Current("Sessions.Items[A].Open")));
        Assert.Equal(3, _history.Current("Sessions.Items[B].Open"));
    }

    // Lower or already higher than the old totals: only the uptime tells the second kind.
    [Theory]
    [InlineData(10)]
    [InlineData(1_000_000)]
    public void AfterARestart_NoRateMixesTheTwoProcesses(long after)
    {
        Feed(1000, 100_000, 100);
        Feed(2000, 101_000, 200);
        CounterRate rate = _history.Rate(Counter)!;
        string[] rates = [MetricPaths.CpuPercent, MetricPaths.AllocationBytesPerSecond, MetricPaths.GcPerSecond];
        Assert.All(rates, path => Assert.False(double.IsNaN(_history.Current(path)), path));
        Assert.True(rate.IsCurrent, "before");

        // Up for half a second, a second after the sample before.
        Feed(3000, 500, after);
        rate = _history.Rate(Counter)!;
        Assert.All(rates, path => Assert.True(double.IsNaN(_history.Current(path)), path));
        Assert.False(rate.IsCurrent, "no rate of the new process yet");
        Assert.Equal(after, rate.Total);

        Feed(4000, 1500, after + 20);
        rate = _history.Rate(Counter)!;
        Assert.All(rates, path => Assert.False(double.IsNaN(_history.Current(path)), path));
        Assert.True(rate.IsCurrent, "one sample later");
        Assert.Equal(20, rate.PerSecond.Latest, 1e-9);
    }

    [Fact]
    public void AfterARestart_TheRateOfASlowCounterTakesFifteenSeconds()
    {
        const long fortnight = 14 * 86_400_000L;
        for (int i = 0; i < 40; i++)
        {
            Feed(i * 1000L, fortnight + (i * 1000), 500);
        }

        Assert.True(_history.Rate(Counter)!.IsCurrent, "before");

        for (int i = 0; i <= 15; i++)
        {
            Feed((40 + i) * 1000L, 500 + (i * 1000), 0);
            CounterRate rate = _history.Rate(Counter)!;
            Assert.Equal(i == 15, rate.IsCurrent);
            Assert.Equal(0, rate.Total);
        }
    }

    [Fact]
    public void ATotalThatDidNotComeAgain_IsNotKnown()
    {
        Feed(1000, 100_000, 100);
        Feed(2000, 101_000, 200);
        Record(3000, """{"Sessions":{"TotalStoresAttempted":null}}""");

        Assert.True(double.IsNaN(_history.Rate(Counter)!.Total));
    }

    [Fact]
    public void AClockSetBack_CostsAFastCounterOneRate()
    {
        const long fortnight = 14 * 86_400_000L;
        long time = 10_000_000;
        for (int i = 0; i < 60; i++)
        {
            time += i == 20 ? -3_600_000 : 1000;
            Feed(time, fortnight + (i * 1000), 25_000_000 + (i * 20));
            CounterRate rate = _history.Rate(Counter)!;

            // The first sample has no rate either, and then the one the clock was set back at.
            Assert.Equal(i is not (0 or 20), rate.IsCurrent);
            Assert.True(!rate.IsCurrent || Math.Abs(rate.PerSecond.Latest - 20) < 1e-9, "20 a second");
        }
    }

    [Fact]
    public void AClockSetBack_CostsASlowCounterFifteenSeconds()
    {
        const long fortnight = 14 * 86_400_000L;
        long time = 10_000_000;
        for (int i = 0; i < 70; i++)
        {
            time += i == 30 ? -3_600_000 : 1000;
            Feed(time, fortnight + (i * 1000), 500 + i);
            CounterRate rate = _history.Rate(Counter)!;
            Assert.True(rate.IsSlow, "a few hundred since a fortnight");
            Assert.Equal(i is (>= 15 and < 30) or >= 45, rate.IsCurrent);
            Assert.True(!rate.IsCurrent || Math.Abs(rate.PerSecond.Latest - 1) < 1e-9, "1 a second");
        }
    }

    [Fact]
    public void AShareIsOfCurrentValuesOnly()
    {
        Record(1000, """{"Sessions":{"TotalStoresAttempted":100,"TotalStoresFailed":50}}""");
        Assert.Equal(50, Remarkable.Share(_history, "Sessions.TotalStoresFailed", out _));

        Record(2000, """{"Sessions":{"TotalStoresAttempted":null,"TotalStoresFailed":50}}""");
        Assert.True(double.IsNaN(Remarkable.Share(_history, "Sessions.TotalStoresFailed", out _)));
    }

    private void Record(long time, string json) => _history.Record(ReportFixtures.Snapshot(time, json), 1000, Asked);

    private void Feed(long time, long uptimeMs, long total)
    {
        Record(time, string.Create(
            CultureInfo.InvariantCulture,
            $$$"""{"Process":{"UptimeMs":{{{uptimeMs}}},"ProcessorCount":4,"CpuTimeMs":{{{total}}},"TotalAllocatedBytes":{{{total}}},"Gen0Collections":{{{total}}}},"Sessions":{"TotalStoresAttempted":{{{total}}}}}"""));
    }
}
