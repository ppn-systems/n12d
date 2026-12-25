// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.Domain.Tests.TestSupport;
using Nalix.Dashboard.TestKit;

namespace Nalix.Dashboard.Domain.Tests.Diagnostics;

/// <summary>
/// Both sides of <see cref="DiagnosticsAnalyzer"/>: silence about a calm server, and speed about a troubled one.
/// </summary>
public sealed class DiagnosticsAnalyzerTests
{
    private readonly DiagnosticsAnalyzer _analyzer = new();

    [Fact]
    public void ClocksAndCountersOfTime_HaveNothingToFind()
    {
        MetricHistory history = new(600);
        for (int i = 0; i < 600; i++)
        {
            string json = string.Create(CultureInfo.InvariantCulture, $$$"""
                {"Process":{"UptimeMs":{{{600_000 + (i * 1000)}}},"CpuTimeMs":{{{1000 + (i * 20)}}},"GcTotalPauseMs":{{{10 + i}}}},
                "ObjectPools":{"UptimeSeconds":{{{600 + i}}},"LastHealthCheckTicks":{{{639_000_000_000_000_000 + (i * 10_000_000L)}}}},
                "Tasks":{"Process":{"UptimeDays":{{{(600 + i) / 86_400.0}}}},"WorkersRunning":{{{10 + (i / 3)}}}}}
                """);
            history.Record(ReportFixtures.Snapshot(SeriesFixtures.At(i), json), 1000);
        }

        foreach (string path in (string[])["Process.UptimeMs", "ObjectPools.UptimeSeconds", "Tasks.Process.UptimeDays",
            "ObjectPools.LastHealthCheckTicks", "Process.CpuTimeMs", "Process.GcTotalPauseMs"])
        {
            Assert.True(history.Get(path)!.Count == 600, path);
            Assert.Empty(_analyzer.Analyze(history, path, []));
        }

        Assert.NotEmpty(_analyzer.Analyze(history, "Tasks.WorkersRunning", []));
        MetricRule limit = new("Process.UptimeMs", RuleDirection.Above, 1000, HoldSeconds: 5);
        Assert.Single(_analyzer.Analyze(history, "Process.UptimeMs", [limit]));
    }

    [Fact]
    public void CalmServer_IsHealthyAtEveryMoment()
    {
        for (int seed = 0; seed < 100; seed++)
        {
            SimulatedServer server = new(seed);
            for (int part = 0; part < 12; part++)
            {
                List<DiagnosticFinding> findings = _analyzer.Analyze(server.Run(60).History, []);
                DiagnosticFinding? worst = findings.FirstOrDefault(static f => f.Severity != FindingSeverity.Info);
                Assert.True(worst is null, $"seed {seed}, second {server.Second}: {worst}");
                Assert.Equal(HealthLevel.Healthy, Verdict(server, findings).Level);
                Assert.True(findings.Count <= 5, $"seed {seed}: {findings.Count} findings");
            }
        }
    }

    [Theory]
    [InlineData("cpu", 35)]
    [InlineData("latency", 35)]
    [InlineData("queue", 60)]
    [InlineData("errors", 60)]
    public void Trouble_IsCriticalSoonAndThenForgotten(string kind, int seconds)
    {
        const int From = 300;
        const int To = 400;
        for (int seed = 0; seed < 20; seed++)
        {
            Random noise = new(seed);
            Func<int, double> only(string name, Func<int, double> trouble, Func<int, double> calm)
                => i => kind == name && i is >= From and < To ? trouble(i - From) : calm(i);
            SimulatedServer server = new(seed)
            {
                Cpu = only("cpu", i => 95 + noise.Next(-3, 4), i => noise.Next(0, 5)),
                Latency = only("latency", i => 2000 + noise.Next(50, 400), i => 5),
                Queue = only("queue", i => i * 40, i => 0),
                Errors = i => kind != "errors" ? 0 : Math.Clamp(i - From, 0, To - From) * 2,
            };

            Assert.Equal(HealthLevel.Healthy, Verdict(server.Run(From)).Level);
            Assert.Equal(HealthLevel.Critical, Verdict(server.Run(seconds)).Level);

            // Long after, the page still lists it and the headline no longer does.
            _ = server.Run(To - From - seconds + 140);
            List<DiagnosticFinding> findings = _analyzer.Analyze(server.History, []);
            Assert.Equal(1, findings.Count(static f => f.Severity == FindingSeverity.Critical));
            Assert.Equal(HealthLevel.Healthy, Verdict(server, findings).Level);
        }
    }

    // Slower than the others: the P95 of one or two slow packets stays high for minutes on a quiet server.
    [Fact]
    public void SlowHandlers_AreCriticalAfterSixMinutesAndThenForgotten()
    {
        const int From = 300;
        const int To = 700;
        for (int seed = 0; seed < 20; seed++)
        {
            SimulatedServer server = new(seed) { HandlerTime = static i => i is >= From and < To ? 1500 : null };

            Assert.Equal(HealthLevel.Healthy, Verdict(server.Run(From)).Level);
            Assert.Equal(HealthLevel.Healthy, Verdict(server.Run(360)).Level);
            Assert.Equal(HealthLevel.Critical, Verdict(server.Run(5)).Level);

            // Some minutes after it is over, the page still lists it and the headline no longer does.
            _ = server.Run(To - server.Second + 180);
            List<DiagnosticFinding> findings = _analyzer.Analyze(server.History, []);
            Assert.Equal(HandlerTimes.P95Path, Assert.Single(findings, static f => f.Severity == FindingSeverity.Critical).Metric);
            Assert.Equal(HealthLevel.Healthy, Verdict(server, findings).Level);
        }
    }

    [Fact]
    public void ClimbingHeap_IsAWarningWithinMinutesAndCriticalOnceDoubled()
    {
        SimulatedServer server = new(1) { Heap = static i => 220 + (Math.Max(0, i - 200) * 1.0) + (i % 15) };
        Assert.Equal(HealthLevel.Healthy, Verdict(server.Run(200)).Level);
        Assert.Equal(HealthLevel.Attention, Verdict(server.Run(200)).Level);
        Assert.Equal(HealthLevel.Critical, Verdict(server.Run(200)).Level);
        Assert.Equal("Process.ManagedHeapBytes", _analyzer.Analyze(server.History, [])[0].Metric);
    }

    // The slower the leak, the later it can be told from the rhythm of the collections.
    [Theory]
    [InlineData(60, 4)]
    [InlineData(20, 8)]
    [InlineData(14, 10)]
    public void ClimbingHeap_IsFoundWithinMinutes(double mibPerMinute, int minutes)
    {
        SimulatedServer server = new(1) { Heap = i => 220 + (i * mibPerMinute / 60) + (i % 14 * 3) };
        Assert.Equal(HealthLevel.Attention, Verdict(server.Run(minutes * 60)).Level);
    }

    [Fact]
    public void ClimbingHeap_WhileTheServerWarmsUp_IsInfo()
    {
        SimulatedServer server = new(1) { Heap = static i => 50 + i, UptimeMs = 5_000 };
        List<DiagnosticFinding> findings = _analyzer.Analyze(server.Run(240).History, []);
        Assert.Equal(FindingSeverity.Info, Assert.Single(findings, static f => f.Kind == FindingKind.Trend).Severity);
    }

    [Fact]
    public void SlowlyGrowingQueue_IsNoticedBeforeItIsLong()
    {
        SimulatedServer server = new(3) { Queue = static i => Math.Max(0, i - 100) / 5 };
        Assert.Equal(HealthLevel.Attention, Verdict(server.Run(420)).Level);
    }

    [Fact]
    public void ThingsGettingBetter_AreNoFinding()
    {
        SimulatedServer server = new(5)
        {
            Cpu = static i => i < 200 ? 60 : 2,
            Latency = static i => i < 200 ? 800 : 20,
            Queue = static i => i < 200 ? 60 : 0,
            Heap = static i => i < 200 ? 900 : 200,
        };
        List<DiagnosticFinding> findings = _analyzer.Analyze(server.Run(400).History, []);
        Assert.DoesNotContain(findings, static f => f.Severity != FindingSeverity.Info || f.Metric is MetricPaths.CpuPercent or MetricPaths.RoundTripMs);
    }

    [Theory]
    [InlineData(3600)]
    [InlineData(30)]
    public void ErrorsDuringAGap_DoNotCountAsAJump(int gap)
    {
        // A hundred errors while nobody looked, and two more within the next twenty seconds.
        SimulatedServer server = new(1) { Errors = i => i < 100 ? 0 : 100 + ((i - 100 - gap) / 12) };
        List<DiagnosticFinding> findings = _analyzer.Analyze(server.Run(100).Sleep(gap).Run(30).History, []);
        DiagnosticFinding errors = Assert.Single(findings, static f => f.Metric == "Dispatch.PipelineMetrics.TotalErrors");
        Assert.Equal((FindingSeverity.Info, 2), (errors.Severity, errors.Score));
    }

    [Fact]
    public void ErrorsThatGoOnAfterAGap_AreStillCritical()
    {
        SimulatedServer server = new(1) { Errors = static i => i * 2 };
        List<DiagnosticFinding> findings = _analyzer.Analyze(server.Run(10).Sleep(600).Run(60).Sleep(300).Run(60).History, []);
        Assert.Equal(new HealthVerdict(HealthLevel.Critical, 1), Verdict(server, findings));
        Assert.All(findings.Where(static f => f.Metric == "Dispatch.PipelineMetrics.TotalErrors"), static f => Assert.InRange(f.Score, 1, 120));
    }

    [Fact]
    public void UnwatchedMetric_IsNeverAnAlarm()
    {
        SimulatedServer server = new(1) { Errors = static i => i * 3 };
        _ = server.Run(300);
        Assert.All(_analyzer.Analyze(server.History, "Process.CpuTimeMs", []), static f => Assert.Equal(FindingSeverity.Info, f.Severity));
        Assert.Empty(_analyzer.Analyze(server.History, "Process.TotalAllocatedBytes", []));
        Assert.Equal(FindingSeverity.Critical, Assert.Single(_analyzer.Analyze(server.History, "Dispatch.PipelineMetrics.TotalErrors", [])).Severity);
    }

    [Fact]
    public void LimitOfTheUser_SpeaksForAnAutomaticFindingThatSaysNoMore()
    {
        SimulatedServer server = new SimulatedServer(1) { Cpu = static i => i < 200 ? 5 : 95 }.Run(300);
        MetricRule rule = new(MetricPaths.CpuPercent, RuleDirection.Above, 70);

        // A warning and a graver automatic finding: both are told.
        Assert.Equal([FindingKind.Spike, FindingKind.Limit], Kinds(rule));
        Assert.Equal([FindingKind.Limit], Kinds(rule with { Severity = FindingSeverity.Critical }));

        IEnumerable<FindingKind> Kinds(MetricRule limit)
            => _analyzer.Analyze(server.History, [limit]).Where(static f => f.Metric == MetricPaths.CpuPercent).Select(static f => f.Kind);
    }

    [Fact]
    public void LimitOfTheUser_ThatHasEnded_HidesNothing()
    {
        // Above 97 for a while, and then still far too high.
        SimulatedServer server = new SimulatedServer(1) { Cpu = static i => i < 200 ? 5 : i < 240 ? 99 : 95 }.Run(300);
        MetricRule rule = new(MetricPaths.CpuPercent, RuleDirection.Above, 97, Severity: FindingSeverity.Critical);
        List<DiagnosticFinding> findings = _analyzer.Analyze(server.History, [rule]);
        Assert.Contains(findings, static f => f.HasEnded);
        Assert.Equal(new HealthVerdict(HealthLevel.Critical, 1), Verdict(server, findings));
    }

    [Theory]
    [InlineData("cpu", MetricPaths.CpuPercent)]
    [InlineData("latency", MetricPaths.RoundTripMs)]
    public void LoadSoonAfterABurst_IsStillCritical(string kind, string metric)
    {
        // The burst must not become part of what is usual.
        Func<int, double> shape(double calm, double high) => i => i is (>= 100 and < 108) or >= 125 ? high : calm;
        SimulatedServer server = new SimulatedServer(1)
        {
            Cpu = kind == "cpu" ? shape(4, 95) : null,
            Latency = kind == "latency" ? shape(200, 2500) : null,
        }.Run(170);
        Assert.Contains(_analyzer.Analyze(server.History, []), f => f.Metric == metric && f.Severity == FindingSeverity.Critical);
    }

    // Nine minutes of a real server that was fine and used to get two dozen critical findings.
    [Fact]
    public void RecordedCalmServer_IsHealthyWithAShortList()
    {
        const double KiB = 1024;
        for (int seed = 0; seed < 20; seed++)
        {
            Random noise = new(seed);
            Func<int, double> with(Func<double> usual, params (int Second, double Value)[] peaks)
                => i => Array.Find(peaks, p => p.Second == i) is { Value: > 0 } peak ? peak.Value : usual();
            SimulatedServer server = new(seed)
            {
                Ingress = with(() => noise.Next(40, 140), (60, 884), (130, 337), (200, 233), (300, 818), (390, 472), (480, 449)),
                Egress = with(() => noise.Next(1500, 4000), (60, 76.4 * KiB), (66, 76.1 * KiB), (130, 14.5 * KiB), (300, 150 * KiB), (390, 88.7 * KiB), (480, 25 * KiB)),
                Allocation = with(() => noise.NextDouble() * 0.9, (60, 10.3), (130, 29.6), (300, 4.4), (390, 14)),
                Cpu = with(() => noise.NextDouble() * 8, (60, 20.1), (300, 25.2), (390, 22.5)),
                Latency = i => i % 29 == 20 ? noise.Next(700, 1400) : noise.Next(150, 260),
                Connections = static i => 5 + (i / 200),
                Timers = static i => 20 + (i / 110),
                Threads = static i => 3 + (i / 180),
                Collections = static i => 4000 + (i / 14) + (i > 250 ? 4 : 0),
                Heap = i => 210 + (i * 8.7 / 60) + (i % 14 * 3),
            };

            // At every moment on the way, not only at the end.
            for (int part = 0; part < 19; part++)
            {
                Assert.Equal(HealthLevel.Healthy, Verdict(server.Run(30)).Level);
            }

            List<DiagnosticFinding> findings = _analyzer.Analyze(server.History, []);
            DiagnosticFinding slow = Assert.Single(findings);
            Assert.Equal((MetricPaths.RoundTripMs, FindingSeverity.Info, NoticeCode.SlowAnswers), (slow.Metric, slow.Severity, slow.Message.Code));
            Assert.InRange((int)slow.Message.Args[2], 17, 20);
        }
    }

    private HealthVerdict Verdict(SimulatedServer server) => Verdict(server, _analyzer.Analyze(server.History, []));

    private static HealthVerdict Verdict(SimulatedServer server, List<DiagnosticFinding> findings)
        => HealthVerdict.From(findings, server.Second, SeriesFixtures.At(server.Second - 1));
}
