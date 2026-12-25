// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.History;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.TestKit;

namespace Nalix.Dashboard.Domain.Tests.Metrics;

/// <summary>
/// Tests for what stands out in a report: <see cref="Remarkable"/>, <see cref="PoolReport"/> and <see cref="HistoryGaps"/>.
/// </summary>
public sealed class RemarkableTests
{
    [Fact]
    public void Share_IsReadFromAReportAndFromItsSamples()
    {
        ObservationSnapshot snapshot = ReportFixtures.Snapshot(1, """
            {"Sessions":{"TotalConsumesAttempted":16378,"TotalConsumesFailed":13318,"TotalStoresAttempted":3,"TotalStoresFailed":1}}
            """);
        MetricHistory history = new(2);
        history.Record(snapshot);
        ReportNode sessions = snapshot.Root.Get("Sessions")!;

        Assert.Equal(81.3, Remarkable.Share(sessions, "TotalConsumesFailed"), 0.1);
        Assert.Equal(81.3, Remarkable.Share(history, "Sessions.TotalConsumesFailed", out string whole), 0.1);
        Assert.Equal("TotalConsumesAttempted", whole);
        Assert.True(double.IsNaN(Remarkable.Share(sessions, "TotalStoresFailed")), "three attempts say nothing");
        Assert.True(double.IsNaN(Remarkable.Share(sessions, "TotalConsumesAttempted")), "no part of anything");
        Assert.True(double.IsNaN(Remarkable.Share(history, "Sessions.Missing", out _)), "never seen");
    }

    [Theory]
    [InlineData("Dropped", 100, 900, 90)]
    [InlineData("Dropped", 5, 900, 99.4)]
    [InlineData("Dropped", 10, 5, double.NaN)]
    [InlineData("SlowCallbacks", 100, 25, 25)]
    public void Share_KnowsWhetherTheFailuresAreAmongTheAttempts(string field, int invoked, int failed, double expected)
    {
        ObservationSnapshot snapshot = ReportFixtures.Snapshot(1, "{\"Connections\":{\"AsyncCallback\":{\"TotalInvoked\":" + invoked + ",\"" + field + "\":" + failed + "}}}");
        MetricHistory history = new(2);
        history.Record(snapshot);
        ReportNode callbacks = snapshot.Root.Get("Connections")!.Get("AsyncCallback")!;

        Assert.Equal(expected, Remarkable.Share(callbacks, field), 0.05);
        Assert.Equal(expected, Remarkable.Share(history, "Connections.AsyncCallback." + field, out string whole), 0.05);
        Assert.Equal("TotalInvoked", whole);
    }

    [Theory]
    [InlineData("UnhealthyPoolCount", 0, Remark.None)]
    [InlineData("UnhealthyPoolCount", 1, Remark.Problem)]
    [InlineData("AverageTimeMs", 2200, Remark.Notable)]
    [InlineData("AverageTimeMs", 12, Remark.None)]
    [InlineData("Uptime", 1e9, Remark.None)]
    [InlineData("HandlerErrors", 1, Remark.Notable)]
    [InlineData("Timeouts", 1, Remark.Notable)]
    [InlineData("Denied", 1, Remark.Notable)]
    [InlineData("HandlerErrors", 0, Remark.None)]
    [InlineData("Timeouts", 0, Remark.None)]
    [InlineData("Denied", 0, Remark.None)]
    [InlineData("P95TimeMs", 1000, Remark.Notable)]
    [InlineData("P95TimeMs", 999, Remark.None)]
    public void Of_KnowsTheValuesThatTell(string field, double value, Remark expected) => Assert.Equal(expected, Remarkable.Of(field, value));

    [Fact]
    public void UnhealthyPools_ComeFirst()
    {
        ReportNode report = ReportFixtures.Snapshot(1, """
            {"ObjectPools":{"PoolCount":3,"Pools":[{"Type":"A.One"},{"Type":"A.Two"},{"Type":"A.Three"}],"UnhealthyPools":[{"Type":"A.Three","ConsecutiveFailures":4}]}}
            """).Root.Get("ObjectPools")!;

        Assert.Equal(["Three"], PoolReport.UnhealthyTypes(report));
        ReportNode sorted = PoolReport.UnhealthyFirst(report);
        Assert.Equal(["PoolCount", "UnhealthyPools", "Pools"], sorted.Children.Select(static c => c.Name));
        Assert.Equal(["A.Three", "A.One", "A.Two"], sorted.Get("Pools")!.Children.Select(static p => p.Get("Type")!.Text));

        ReportNode healthy = ReportNode.CreateObject("ObjectPools", [ReportNode.CreateNumber("PoolCount", 3)]);
        Assert.Same(healthy, PoolReport.UnhealthyFirst(healthy));
        Assert.Empty(PoolReport.UnhealthyTypes(healthy));
    }

    [Fact]
    public void HistoryGaps_AreMeasuredAgainstTheUsualDistance()
    {
        // Recorded in every second bucket, and not at all from 10 to 29.
        double[] values = [.. Enumerable.Range(0, 40).Select(static i => i % 2 == 1 || i is >= 10 and < 30 ? double.NaN : i)];
        long[] times = [.. Enumerable.Range(0, 40).Select(static i => i * 60_000L)];
        Assert.Equal([30], HistoryGaps.Find(times, values));
        Assert.Empty(HistoryGaps.Find(times, new double[40]));
        Assert.Empty(HistoryGaps.Find([1], [1]));
    }
}
