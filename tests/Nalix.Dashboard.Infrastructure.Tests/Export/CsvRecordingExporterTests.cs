// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Recording;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.Infrastructure.Export;
using Nalix.Dashboard.TestKit;

namespace Nalix.Dashboard.Infrastructure.Tests.Export;

/// <summary>
/// Tests for <see cref="CsvRecordingExporter"/>.
/// </summary>
public sealed class CsvRecordingExporterTests
{
    [Fact]
    public void Export_LateColumn_LeavesEarlierRowsEmpty()
    {
        MetricHistory history = new(10);
        MetricRecorder recorder = new();
        recorder.Start();

        Sample(ReportFixtures.Snapshot(1000, """{"Connections":{"TotalConnections":1}}"""));
        Sample(ReportFixtures.Snapshot(2000, """{"Connections":{"TotalConnections":2,"ShardCount":4}}"""));

        void Sample(ObservationSnapshot snapshot)
        {
            history.Record(snapshot);
            recorder.Capture(history, snapshot);
        }

        string csv = Encoding.UTF8.GetString(new CsvRecordingExporter().Export(recorder.ToTable()));
        string[] lines = csv.TrimEnd('\n').Split('\n');
        Assert.Equal(3, lines.Length);
        Assert.Equal("timestamp_utc,Connections.ShardCount,Connections.TotalConnections,Dashboard.PayloadBytes,Dashboard.RoundTripMs", lines[0]);
        Assert.True(lines[1].Contains(",,1,", StringComparison.Ordinal), "first row has an empty late column: " + lines[1]);
        Assert.True(lines[2].Contains(",4,2,", StringComparison.Ordinal), "second row has both values: " + lines[2]);
    }
}
