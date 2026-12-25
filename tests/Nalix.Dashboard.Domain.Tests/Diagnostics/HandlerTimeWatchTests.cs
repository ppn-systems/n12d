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
/// The watch of <see cref="HandlerTimes.P95Path"/>, one sample a second.
/// </summary>
public sealed class HandlerTimeWatchTests
{
    [Fact]
    public void HandlersThatAreSlowForFiveMinutes_AreAWarning()
    {
        DiagnosticFinding finding = Assert.Single(Analyze(600, static i => i < 300 ? 5 : 400));
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.Equal(new Quantity(HandlerTimes.P95Path, 400), finding.Message.Args[0]);
    }

    [Theory]
    [InlineData(5, 1500, FindingSeverity.Critical)]
    [InlineData(5, 99, null)] // far above the usual, and below 100 ms
    [InlineData(5, 100, FindingSeverity.Warning)]
    [InlineData(50, 120, null)] // above 100 ms, and not three times the usual
    [InlineData(90, 260, null)]
    [InlineData(90, 280, FindingSeverity.Warning)]
    [InlineData(90, 1000, FindingSeverity.Critical)]
    public void SlowIsAlsoThreeTimesTheUsual(double usual, double slow, FindingSeverity? expected)
        => Assert.Equal(expected, Analyze(600, i => i < 300 ? usual : slow).SingleOrDefault()?.Severity);

    // The one packet is the P95 for as long as it stays in the window of the server, two minutes at most.
    [Theory]
    [InlineData(2.0)]
    [InlineData(null)]
    public void OneSlowPacketOnAQuietServer_IsNeverAFinding(double? before)
        => Assert.Empty(Analyze(900, i => i < 400 ? before : i < 520 ? 5000 : null));

    [Theory]
    [InlineData(400, null)]
    [InlineData(1500, FindingSeverity.Warning)]
    [InlineData(9000, FindingSeverity.Warning)]
    public void AServerThatIsAlwaysSlow_IsAtMostAWarning(double time, FindingSeverity? expected)
        => Assert.Equal(expected, Analyze(600, _ => time).SingleOrDefault()?.Severity);

    [Theory]
    [InlineData(149, null)]
    [InlineData(151, FindingSeverity.Warning)]
    public void SlowHasToLastLongerThanOneWindowOfTheServer(int seconds, FindingSeverity? expected)
        => Assert.Equal(expected, Analyze(700, i => i < 300 || i >= 300 + seconds ? 5 : 400).FirstOrDefault(static f => f.Severity != FindingSeverity.Info)?.Severity);

    private static List<DiagnosticFinding> Analyze(int seconds, Func<int, double?> p95)
    {
        MetricHistory history = new(seconds);
        for (int i = 0; i < seconds; i++)
        {
            string value = p95(i)?.ToString(CultureInfo.InvariantCulture) ?? "null";
            history.Record(ReportFixtures.Snapshot(SeriesFixtures.At(i), "{\"Dispatch\":{\"PipelineMetrics\":{\"P95TimeMs\":" + value + "}}}"), 1000);
        }

        return new DiagnosticsAnalyzer().Analyze(history, []);
    }
}
