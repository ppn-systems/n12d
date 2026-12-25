// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.TestKit;

namespace Nalix.Dashboard.Domain.Tests.Metrics;

/// <summary>
/// Tests for <see cref="HandlerTimes"/>.
/// </summary>
public sealed class HandlerTimesTests
{
    [Fact]
    public void APercentileThatWasANumberAndIsNullNow_IsNoNumber()
    {
        MetricHistory history = new(5);
        ReportNode before = Dispatch(history, 1000, """{"P95TimeMs":40}""");
        Assert.Equal(40, HandlerTimes.Read(before, "P95TimeMs"));

        ReportNode now = Dispatch(history, 2000, """{"P95TimeMs":null}""");
        Assert.True(double.IsNaN(HandlerTimes.Read(now, "P95TimeMs")!.Value), "nothing ran");
        Assert.Equal(40, history.Get(HandlerTimes.P95Path)!.Latest); // which is why the samples cannot say it
    }

    [Fact]
    public void AnOlderServer_DoesNotSendIt()
    {
        Assert.Null(HandlerTimes.Read(Dispatch(new(2), 1000, """{"AverageTimeMs":0.4}"""), "P95TimeMs"));
        Assert.Null(HandlerTimes.Read(null, "P95TimeMs"));
    }

    private static ReportNode Dispatch(MetricHistory history, long time, string pipeline)
    {
        ObservationSnapshot snapshot = ReportFixtures.Snapshot(time, "{\"Dispatch\":{\"PipelineMetrics\":" + pipeline + "}}");
        history.Record(snapshot, 1000);
        return snapshot.Get(Sections.Dispatch)!;
    }
}
