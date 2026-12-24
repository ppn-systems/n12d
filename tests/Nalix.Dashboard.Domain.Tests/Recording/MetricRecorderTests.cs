// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Recording;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.TestKit;

namespace Nalix.Dashboard.Domain.Tests.Recording;

/// <summary>
/// Tests for <see cref="MetricRecorder"/>.
/// </summary>
public sealed class MetricRecorderTests
{
    [Fact]
    public void Capture_LongList_RecordsWhatTheHistoryLeavesOut()
    {
        (MetricRecorder recorder, MetricHistory history) = Record(300);

        Assert.Null(history.Get("ObjectPools.Pools[P299].Gets"));
        RecordingTable table = recorder.ToTable();
        double[] row = new double[table.Columns.Count];
        Assert.Equal(1000, table.CopyRow(0, row));
        Assert.Equal(299, row[table.Columns.ToList().IndexOf("ObjectPools.Pools[P299].Gets")], 0);

        // 300 pools with two values, the pool count, round trip and payload size.
        Assert.Equal(603, recorder.ColumnCount);
        Assert.Equal(0, recorder.OmittedCount);
    }

    [Fact]
    public void Capture_MoreValuesThanColumns_CountsWhatIsLeftOutAndKeepsTheTotals()
    {
        (MetricRecorder recorder, _) = Record(3000);

        Assert.Equal(MetricRecorder.MaxColumns, recorder.ColumnCount);
        Assert.Equal(6003 - MetricRecorder.MaxColumns, recorder.OmittedCount);
        Assert.Contains("ObjectPools.PoolCount", recorder.ToTable().Columns);
        Assert.Contains(MetricPaths.RoundTripMs, recorder.ToTable().Columns);
    }

    [Fact]
    public void Duration_StandsStillOnceStopped()
    {
        ManualTime time = new();
        MetricRecorder recorder = new(time);
        Assert.Null(recorder.Duration);

        recorder.Start();
        time.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(TimeSpan.FromMinutes(5), recorder.Duration);
        recorder.Stop();
        time.Advance(TimeSpan.FromHours(1));
        recorder.Stop();
        Assert.Equal(TimeSpan.FromMinutes(5), recorder.Duration);

        recorder.Clear();
        Assert.Null(recorder.Duration);
        recorder.Start();
        Assert.Equal(TimeSpan.Zero, recorder.Duration);
    }

    [Fact]
    public void Duration_StandsStillAfterTheLastRow()
    {
        ManualTime time = new();
        MetricRecorder recorder = new(time);
        MetricHistory history = new(2);
        ObservationSnapshot snapshot = ReportFixtures.Snapshot(1000, """{"Sessions":{"TotalStoresAttempted":1}}""");
        history.Record(snapshot);
        recorder.Start();
        for (int i = 0; i < MetricRecorder.MaxRows; i++)
        {
            recorder.Capture(history, snapshot);
        }

        time.Advance(TimeSpan.FromMinutes(5));
        recorder.Capture(history, snapshot);
        time.Advance(TimeSpan.FromHours(1));

        Assert.False(recorder.IsRecording, "full");
        Assert.Equal(TimeSpan.FromMinutes(5), recorder.Duration);
    }

    private static (MetricRecorder Recorder, MetricHistory History) Record(int pools)
    {
        MetricRecorder recorder = new();
        MetricHistory history = new(10);
        string items = string.Join(',', Enumerable.Range(0, pools).Select(static i => "{\"Type\":\"P" + i + "\",\"Gets\":" + i + ",\"Hits\":1}"));
        ObservationSnapshot snapshot = ReportFixtures.Snapshot(1000, "{\"ObjectPools\":{\"Pools\":[" + items + "],\"PoolCount\":" + pools + "}}");
        recorder.Start();
        history.Record(snapshot);
        recorder.Capture(history, snapshot);
        return (recorder, history);
    }
}
