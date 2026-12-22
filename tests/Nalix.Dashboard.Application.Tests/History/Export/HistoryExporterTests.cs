// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.History.Export;
using Nalix.Dashboard.Application.Tests.TestSupport;
using Nalix.Dashboard.Domain.History.Export;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Application.Tests.History.Export;

/// <summary>
/// Tests for HistoryExporter: what comes out has to be what was recorded, whatever pieces it came in.
/// </summary>
public sealed class HistoryExporterTests
{
    private const long Second = 1000;
    private const long Minute = 60 * Second;
    private const long Hour = 60 * Minute;
    private const long Day = 24 * Hour;

    // 2026-12-16T00:00:00Z
    private const long Start = 1_781_568_000_000 + (183 * Day);

    private static readonly string[] s_metrics = ["Process.UptimeMs", "a", "b", "c"];

    private readonly FakeFile _file = new();

    [Fact]
    public async Task EverySample_SeveralDays_HasEachSampleOnceInOrder()
    {
        FakeHistoryServer server = new();
        server.Record(Start + 3210, Start + (2 * Day) + (5 * Hour), s_metrics);
        HistoryExportResult result = await RunAsync(server, new(["a", "b"], Start, Start + (3 * Day), 0, false, HistoryFileFormat.CsvWide));

        Assert.Equal(server.Samples.Count, result.Rows);
        Assert.Equal(0, result.SharedBuckets);
        Assert.Equal(server.Samples.Values.Select(static s => (double)s["a"]), _file.Rows.Select(static r => r.Values[0]));
        Assert.Equal(server.Samples.Values.Select(static s => (double)s["b"]), _file.Rows.Select(static r => r.Values[1]));
        Assert.All(_file.Rows.Zip(server.Samples.Keys), static p => Assert.InRange(p.First.Time - p.Second, -20, 20));
        Assert.Equal(result.Rows * 100, _file.Appended);
        Assert.Equal(result.FileName, _file.SavedAs);
    }

    [Fact]
    public async Task EverySample_RestartInTheMiddle_LosesNothingAndKeepsTheGap()
    {
        FakeHistoryServer server = new();
        server.Record(Start, Start + (6 * Hour), s_metrics);

        // The new run ticks half an interval off, right on the edges of the buckets.
        server.Record(Start + (8 * Hour) + (5 * Second) - 6, Start + (20 * Hour), s_metrics);
        HistoryExportResult result = await RunAsync(server, new(["a"], Start, Start + Day - 1, 0, false, HistoryFileFormat.CsvWide));

        Assert.Equal(server.Samples.Values.Select(static s => (double)s["a"]), _file.Rows.Select(static r => r.Values[0]));
        Assert.Equal(0, result.SharedBuckets);
        Assert.DoesNotContain(_file.Rows, static r => r.Time > Start + (6 * Hour) + (10 * Second) && r.Time < Start + (8 * Hour) - (10 * Second));
        Assert.True(_file.Rows.Zip(_file.Rows.Skip(1)).All(static p => p.First.Time < p.Second.Time), "times go up");
    }

    [Fact]
    public async Task EverySample_PartOfADay_StaysInside()
    {
        FakeHistoryServer server = new();
        server.Record(Start, Start + Day - 1, s_metrics);
        long from = Start + (5 * Hour) + 4000;
        long to = Start + (6 * Hour) + 4000;
        _ = await RunAsync(server, new(["a"], from, to, 0, false, HistoryFileFormat.CsvWide));

        Assert.Equal(360, _file.Rows.Count);
        Assert.All(_file.Rows, r => Assert.InRange(r.Time, from, to));
    }

    [Fact]
    public async Task ManyMetrics_AreSplitAndJoinedInOrder()
    {
        string[] many = [.. Enumerable.Range(0, 75).Select(static i => $"Section.Metric{i:00}")];
        FakeHistoryServer server = new();
        server.Record(Start, Start + (3 * Hour), many);
        _ = await RunAsync(server, new(many, Start, Start + Day, 0, false, HistoryFileFormat.CsvWide));

        Assert.Equal(server.Samples.Count, _file.Rows.Count);
        Assert.All(_file.Rows.Zip(server.Samples.Values), p => Assert.Equal(many.Select(m => (double)p.Second[m]), p.First.Values));
        Assert.All(server.Queries, static q => Assert.InRange(q.Metrics, 1, 32));
    }

    [Fact]
    public async Task ServerWithASmallBudget_IsAskedAgainInSmallerPieces()
    {
        FakeHistoryServer server = new() { Budget = 8 * 1024 };
        server.Record(Start, Start + (12 * Hour), s_metrics);
        HistoryExportResult result = await RunAsync(server, new(["a", "b", "c"], Start, Start + Day, 0, false, HistoryFileFormat.CsvWide));

        Assert.Equal(server.Samples.Values.Select(static s => (double)s["c"]), _file.Rows.Select(static r => r.Values[2]));
        Assert.Equal(server.Queries.Count, result.Requests);
        Assert.True(server.Queries.Count < 110, "learns the budget once: " + server.Queries.Count);
    }

    [Fact]
    public async Task Averages_AreTheServersOnARegularGrid_WithEmptyBuckets()
    {
        FakeHistoryServer server = new();
        server.Record(Start + (10 * Minute), Start + Hour, s_metrics);
        server.Record(Start + (2 * Day), Start + (2 * Day) + Hour, s_metrics);
        HistoryExportResult result = await RunAsync(server, new(["a"], Start, Start + (4 * Day), 5 * Minute, false, HistoryFileFormat.CsvWide));

        Assert.Equal(Start + (10 * Minute), _file.Rows[0].Time);
        Assert.All(_file.Rows.Zip(_file.Rows.Skip(1)), static p => Assert.Equal(5 * Minute, p.Second.Time - p.First.Time));
        foreach ((long time, double[] values) in _file.Rows)
        {
            float[] inside = [.. server.Samples.Where(s => s.Key >= time && s.Key < time + (5 * Minute)).Select(static s => s.Value["a"])];
            Assert.Equal(inside.Length == 0 ? double.NaN : inside.Average(), values[0], 3);
            Assert.Equal(inside.Length == 0 ? double.NaN : inside.Max(), values[1]);
        }

        Assert.Contains(_file.Rows, static r => double.IsNaN(r.Values[0]));
        Assert.True(result.Requests <= 3, "nothing is asked for the days in between: " + result.Requests);
    }

    [Fact]
    public async Task AveragesWithMinimum_AreWorkedOutFromEverySample()
    {
        FakeHistoryServer server = new();

        // Off the grid by almost nothing, so samples fall on both sides of the bucket edges.
        server.Record(Start - 5, Start + (5 * Hour), s_metrics);
        _ = await RunAsync(server, new(["a"], Start, Start + Day, Minute, true, HistoryFileFormat.CsvWide));

        foreach ((long time, double[] values) in _file.Rows)
        {
            float[] inside = [.. server.Samples.Where(s => s.Key >= time && s.Key < time + Minute).Select(static s => s.Value["a"])];
            Assert.Equal(((double)inside.Min(), (double)inside.Max()), (values[1], values[2]));
            Assert.Equal(inside.Average(), values[0], 2);
        }
    }

    [Fact]
    public async Task Summary_OfSamples_IsExact()
    {
        FakeHistoryServer server = new();
        server.Record(Start, Start + (9 * Hour), s_metrics);
        HistoryExportResult result = await RunAsync(server, new(["a"], Start, Start + Day, 0, false, HistoryFileFormat.CsvWide));

        double[] sorted = [.. server.Samples.Values.Select(static s => (double)s["a"]).Order()];
        double position = (sorted.Length - 1) * 0.95;
        double expected = sorted[(int)position] + ((sorted[(int)position + 1] - sorted[(int)position]) * (position - (int)position));
        MetricSummary summary = Assert.Single(result.Summary);
        Assert.Equal(sorted[0], summary.Minimum);
        Assert.Equal(sorted[^1], summary.Maximum);
        Assert.Equal(sorted.Average(), summary.Average, 6);
        Assert.Equal(expected, summary.Percentile95, 6);
    }

    [Fact]
    public async Task Cancel_StopsAskingAndSavesNothing()
    {
        using CancellationTokenSource cancel = new();
        FakeHistoryServer server = new() { Before = n => n == 3 ? cancel.CancelAsync() : Task.CompletedTask };
        server.Record(Start, Start + Day - 1, s_metrics);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(server, new(["a"], Start, Start + Day, 0, false, HistoryFileFormat.CsvWide), cancel.Token));

        Assert.Equal(3, server.Queries.Count);
        Assert.Null(_file.SavedAs);
        Assert.True(_file.Dropped, "thrown away");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LostConnection_ExplainsAndSavesNothing(bool cancelledBySdk)
    {
        FakeHistoryServer server = new()
        {
            Before = n => n < 4 ? Task.CompletedTask : throw (cancelledBySdk ? new TaskCanceledException() : new NoticeException(new Notice(NoticeCode.NotConnected))),
        };
        server.Record(Start, Start + Day - 1, s_metrics);
        NoticeException error = await Assert.ThrowsAsync<NoticeException>(() => RunAsync(server, new(["a"], Start, Start + Day, 0, false, HistoryFileFormat.CsvWide)));

        Assert.Equal(NoticeCode.ExportFailed, error.Notice.Code);
        Assert.InRange((int)error.Notice.Args[0], 20, 60);
        Assert.Equal(NoticeCode.AnswerLost, ((Notice)error.Notice.Args[1]).Code);
        Assert.Null(_file.SavedAs);
        Assert.True(_file.Dropped, "thrown away");
    }

    [Fact]
    public async Task SlowAnswer_IsAskedForAgain()
    {
        FakeHistoryServer server = new() { Before = static n => n == 2 ? throw new TimeoutException() : Task.CompletedTask };
        server.Record(Start, Start + Day - 1, s_metrics);
        HistoryExportResult result = await RunAsync(server, new(["a"], Start, Start + Day, 0, false, HistoryFileFormat.CsvWide));
        Assert.Equal(server.Samples.Count, result.Rows);
    }

    [Fact]
    public async Task NothingRecorded_SaysSo()
    {
        FakeHistoryServer server = new();
        server.Record(Start, Start + Hour, s_metrics);
        NoticeException error = await Assert.ThrowsAsync<NoticeException>(
            () => RunAsync(server, new(["a"], Start + (5 * Hour), Start + (6 * Hour), 0, false, HistoryFileFormat.CsvWide)));
        Assert.Equal(NoticeCode.ExportEmpty, error.Notice.Code);
    }

    [Fact]
    public async Task Pauses_BetweenRequests_AndReportsProgressToTheEnd()
    {
        FakeHistoryServer server = new();
        server.Record(Start, Start + Day - 1, s_metrics);
        int pauses = 0;
        List<HistoryExportProgress> progress = [];
        HistoryExporter exporter = new(server, _file, _file, (_, _) =>
        {
            pauses++;
            return Task.CompletedTask;
        });
        HistoryExportResult result = await exporter.RunAsync(
            Info(new(["a"], Start, Start + Day, 0, false, HistoryFileFormat.CsvWide)), progress.Add, TestContext.Current.CancellationToken);

        Assert.Equal(result.Requests, pauses);
        Assert.Equal(1, progress[^1].Done, 6);
        Assert.True(progress.Zip(progress.Skip(1)).All(static p => p.First.Done <= p.Second.Done), "never goes back");
    }

    private Task<HistoryExportResult> RunAsync(FakeHistoryServer server, HistoryExportRequest request, CancellationToken? ct = null)
        => new HistoryExporter(server, _file, _file, static (_, _) => Task.CompletedTask).RunAsync(Info(request), null, ct ?? TestContext.Current.CancellationToken);

    private static HistoryFileInfo Info(HistoryExportRequest request)
        => new(request, "test", 10_000, TimeZoneInfo.Utc, request.Metrics, new("", "", "", "", "", "", "", "", "", "", "", "", "", "", []));
}
