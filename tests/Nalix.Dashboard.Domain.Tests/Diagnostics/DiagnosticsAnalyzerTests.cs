// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Tests.TestSupport;

namespace Nalix.Dashboard.Domain.Tests.Diagnostics;

/// <summary>
/// Both sides of <see cref="DiagnosticsAnalyzer"/>: silence about a calm server, and speed about a troubled one.
/// </summary>
public sealed class DiagnosticsAnalyzerTests
{
    private readonly DiagnosticsAnalyzer _analyzer = new();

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

    [Fact]
    public void ClimbingHeap_IsAWarningWithinMinutesAndCriticalOnceDoubled()
    {
        SimulatedServer server = new(1) { Heap = static i => 220 + (Math.Max(0, i - 200) * 1.0) + (i % 15) };
        Assert.Equal(HealthLevel.Healthy, Verdict(server.Run(200)).Level);
        Assert.Equal(HealthLevel.Attention, Verdict(server.Run(200)).Level);
        Assert.Equal(HealthLevel.Critical, Verdict(server.Run(200)).Level);
        Assert.Equal("Process.ManagedHeapBytes", _analyzer.Analyze(server.History, [])[0].Metric);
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

    private HealthVerdict Verdict(SimulatedServer server) => Verdict(server, _analyzer.Analyze(server.History, []));

    private static HealthVerdict Verdict(SimulatedServer server, List<DiagnosticFinding> findings)
        => HealthVerdict.From(findings, server.Second, SeriesFixtures.At(server.Second - 1));
}
