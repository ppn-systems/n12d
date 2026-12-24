// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.TestKit;

namespace Nalix.Dashboard.Domain.Tests.Metrics;

/// <summary>
/// Tests for <see cref="MetricHistory.Change"/>.
/// </summary>
public sealed class CounterGrowthTests
{
    private const string Path = "Sessions.TotalStoresAttempted";

    [Fact]
    public void Restart_CountsWhatWasCountedSince()
    {
        MetricHistory history = new(10);
        Record(history, 1000, 60_000, 900_000);
        Record(history, 2000, 61_000, 1_000_000);
        Record(history, 3000, 500, 5000);

        Assert.Equal(105_000, history.Change(Path));
    }

    [Fact]
    public void FallWithoutARestart_CountsAsNothing()
    {
        MetricHistory history = new(10);
        Record(history, 1000, 60_000, 900_000);
        Record(history, 2000, 61_000, 1_000_000);
        Record(history, 3000, 62_000, 5000);

        Assert.Equal(100_000, history.Change(Path));
    }

    [Fact]
    public void Gap_CountsWhatWasGainedInIt()
    {
        MetricHistory history = new(10);
        Record(history, 1000, 60_000, 100);
        Record(history, 900_000, 959_000, 700);

        Assert.Equal(600, history.Change(Path));
    }

    [Fact]
    public void RestartWhileTheCounterWasNotSampled_IsSeenInTheUptime()
    {
        MetricHistory history = new(10);
        Record(history, 1000, 60_000, 900);
        Record(history, 2000, 500, null);
        Record(history, 90_000, 88_500, 40);

        Assert.Equal(40, history.Change(Path));
    }

    [Fact]
    public void FullRing_HasTheGrowthOfTheKeptSamples()
    {
        MetricHistory history = new(3);
        for (int i = 1; i <= 10; i++)
        {
            Record(history, i * 1000, i * 1000, i * i);
        }

        Assert.Equal((10 * 10) - (8 * 8), history.Change(Path));
    }

    [Fact]
    public void Change_IsTheSameLateOrAtEverySample()
    {
        for (int seed = 0; seed < 100; seed++)
        {
            Random random = new(seed);
            MetricHistory late = new(20);
            MetricHistory often = new(20);
            long uptime = 0;
            for (int i = 1; i <= 90; i++)
            {
                uptime = random.Next(10) == 0 ? 1 : uptime + 1000;
                long total = random.Next(1000);
                Record(late, i * 1000L, uptime, total);
                Record(often, i * 1000L, uptime, total);

                // Asked at most samples, and now and then not for longer than the ring holds.
                if (i is < 30 or > 60 && random.Next(3) > 0)
                {
                    _ = often.Change(Path);
                }
            }

            Assert.Equal(late.Change(Path), often.Change(Path));
        }
    }

    [Fact]
    public void Change_OfAGaugeIsTheLatestLessTheOldest()
    {
        MetricHistory history = new(10);
        history.Record(ReportFixtures.Snapshot(1000, """{"Dispatch":{"TotalPackets":9}}"""));
        history.Record(ReportFixtures.Snapshot(2000, """{"Dispatch":{"TotalPackets":4}}"""));

        Assert.Equal(-5, history.Change("Dispatch.TotalPackets"));
        Assert.True(double.IsNaN(history.Change("Dispatch.Missing")), "never seen");
    }

    [Fact]
    public void RandomSeries_AgreeWithASumOverThePlainList()
    {
        for (int seed = 0; seed < 2000; seed++)
        {
            Random random = new(seed);
            int capacity = random.Next(2, 30);
            MetricHistory history = new(capacity);
            List<(long Time, long Uptime, long? Total)> samples = [];
            long time = 0;
            long uptime = 10_000;
            long total = 1000;
            for (int i = random.Next(2, 80); i > 0; i--)
            {
                long passed = random.Next(10) == 0 ? random.Next(5000, 100_000) : 1000;
                time += passed;
                uptime += passed;
                total += random.Next(100);
                if (random.Next(12) == 0)
                {
                    uptime = random.Next(1, 5000);
                    total = random.Next(random.Next(2) == 0 ? 50 : 5000);
                }
                else if (random.Next(15) == 0)
                {
                    total -= random.Next(100);
                }

                // Now and then the counter's section was not asked for.
                long? sampled = random.Next(8) == 0 ? null : total;
                samples.Add((time, uptime, sampled));
                Record(history, time, uptime, sampled);
            }

            double actual = history.Change(Path);
            (long Time, long Uptime, long? Total)[] kept = [.. samples.Where(static s => s.Total is not null).TakeLast(capacity)];
            if (kept.Length == 0)
            {
                Assert.True(double.IsNaN(actual), "never seen");
                continue;
            }

            (long Time, long Uptime, long? Total)[] uptimes = [.. samples.TakeLast(capacity)];
            long expected = 0;
            for (int i = 1; i < kept.Length; i++)
            {
                long since = kept[i - 1].Time;
                long until = kept[i].Time;
                long step = kept[i].Total!.Value - kept[i - 1].Total!.Value;
                (long Time, long Uptime, long? Total)[] between = [.. uptimes.Where(s => s.Time >= since && s.Time <= until)];
                bool restarted = between.Zip(between.Skip(1)).Any(static pair => pair.Second.Uptime < pair.First.Uptime);
                expected += step >= 0 ? step : restarted ? kept[i].Total!.Value : 0;
            }

            Assert.True(expected == actual, $"seed {seed}: {expected} expected, {actual}");
        }
    }

    private static void Record(MetricHistory history, long time, long uptime, long? total)
    {
        string sessions = total is { } value ? string.Create(CultureInfo.InvariantCulture, $",\"Sessions\":{{\"TotalStoresAttempted\":{value}}}") : string.Empty;
        history.Record(ReportFixtures.Snapshot(time, string.Create(CultureInfo.InvariantCulture, $"{{\"Process\":{{\"UptimeMs\":{uptime}}}{sessions}}}")));
    }
}
