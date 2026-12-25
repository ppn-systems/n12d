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
/// The watch of <see cref="HandlerTimes.P95Path"/>, one sample a second unless a test says otherwise.
/// </summary>
public sealed class HandlerTimeWatchTests
{
    [Fact]
    public void HandlersThatAreSlowForTenMinutes_AreAWarning()
    {
        DiagnosticFinding finding = Assert.Single(Analyze(900, static i => i < 300 ? 5 : 400));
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
        => Assert.Equal(expected, Analyze(900, i => i < 300 ? usual : slow).SingleOrDefault()?.Severity);

    // The one packet is the P95 for as long as it stays in the window of the server: up to 121 samples, one a second.
    [Theory]
    [InlineData(2.0)]
    [InlineData(null)]
    public void OneSlowPacketOnAQuietServer_IsNeverAFinding(double? before)
        => Assert.Empty(Analyze(900, i => i < 400 ? before : i < 521 ? 5000 : null));

    [Theory]
    [InlineData(1, 121)]
    [InlineData(10, 13)]
    public void TwoSlowPacketsOnAQuietServer_AreNeverAFinding(int interval, int samples)
    {
        const int First = 600;
        for (int distance = 0; distance <= 360; distance += 20)
        {
            int[] packets = [First / interval, (First + distance) / interval];
            List<DiagnosticFinding> findings = Analyze(1800 / interval, i => packets.Any(p => i >= p && i < p + samples) ? 5000 : 5, interval);
            Assert.True(findings.Count == 0, $"{distance} s apart: {findings.FirstOrDefault()}");
        }
    }

    [Theory]
    [InlineData(400, null)]
    [InlineData(1500, FindingSeverity.Warning)]
    [InlineData(9000, FindingSeverity.Warning)]
    public void AServerThatIsAlwaysSlow_IsAtMostAWarning(double time, FindingSeverity? expected)
        => Assert.Equal(expected, Analyze(600, _ => time).SingleOrDefault()?.Severity);

    [Theory]
    [InlineData(359, null)]
    [InlineData(361, FindingSeverity.Warning)]
    public void SlowHasToLastLongerThanTwoSlowPacketsCanKeepItUp(int seconds, FindingSeverity? expected)
        => Assert.Equal(expected, Analyze(700, i => i < 300 || i >= 300 + seconds ? 5 : 400).FirstOrDefault(static f => f.Severity != FindingSeverity.Info)?.Severity);

    private static List<DiagnosticFinding> Analyze(int count, Func<int, double?> p95, int interval = 1)
    {
        MetricHistory history = new(count);
        for (int i = 0; i < count; i++)
        {
            string value = p95(i)?.ToString(CultureInfo.InvariantCulture) ?? "null";
            history.Record(ReportFixtures.Snapshot(SeriesFixtures.At(i * interval), "{\"Dispatch\":{\"PipelineMetrics\":{\"P95TimeMs\":" + value + "}}}"), interval * 1000);
        }

        return new DiagnosticsAnalyzer().Analyze(history, []);
    }
}
