// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.History;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Application.Tests.TestSupport;
using Nalix.Dashboard.Domain.History;

namespace Nalix.Dashboard.Application.Tests.History;

/// <summary>
/// Tests for HistoryExplorer.
/// </summary>
public sealed class HistoryExplorerTests
{
    [Fact]
    public async Task Refresh_PreselectsKnownMetricsAndLoadsThem()
    {
        FakeReader reader = new();
        using HistoryExplorer explorer = await LoadedAsync(reader);
        Assert.Equal("Process.CpuPercent", string.Join(',', explorer.Selected));
        Assert.Single(reader.Queries);
        Assert.NotNull(explorer.Find("Process.CpuPercent"));
    }

    [Fact]
    public async Task Toggle_Burst_SendsOneRequest_AndStopsAtTheLimit()
    {
        FakeReader reader = new();
        using HistoryExplorer explorer = await LoadedAsync(reader);
        for (int i = 0; i < 9; i++)
        {
            explorer.Toggle("x" + i);
        }

        Assert.Equal(HistoryExplorer.MaxSelected, explorer.Selected.Count);
        Assert.True(SpinWait.SpinUntil(() => reader.Queries.Count == 2, 5000), "one debounced request");
        Assert.Equal(HistoryExplorer.MaxSelected, reader.Queries[1]);
    }

    [Fact]
    public async Task SetRange_Invalid_ExplainsAndDoesNotAsk()
    {
        FakeReader reader = new();
        using HistoryExplorer explorer = await LoadedAsync(reader);
        explorer.SetRange(HistoryRange.Between(null, null));
        Assert.True(SpinWait.SpinUntil(() => explorer.RangeError is not null, 5000), "says why");
        Assert.Single(reader.Queries);
    }

    [Theory]
    [InlineData(1, 10_000)]
    [InlineData(24, 300_000)]
    [InlineData(168, 1_200_000)]
    public async Task Range_IsReadInRoundSteps_OnTheClock(int hours, long expected)
    {
        FakeHistoryServer server = new();
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        server.Record(now - 600_000, now, "Process.CpuPercent");
        server.Record(now - (8 * 86_400_000L), now - (8 * 86_400_000L), "Process.CpuPercent");
        using HistoryExplorer explorer = new(server);
        await explorer.RefreshAsync();
        explorer.SetRange(HistoryRange.Ending(TimeSpan.FromHours(hours)));

        Assert.True(SpinWait.SpinUntil(() => explorer.Series?.StepMs == expected && !explorer.IsLoadingSeries, 5000), $"step {explorer.Series?.StepMs}");
        Assert.Equal(0, server.Queries[^1].From % expected);
    }

    private static async Task<HistoryExplorer> LoadedAsync(FakeReader reader)
    {
        HistoryExplorer explorer = new(reader);
        await explorer.RefreshAsync();
        return explorer;
    }

    private sealed class FakeReader : IHistoryReader
    {
        public List<int> Queries { get; } = [];

        public Task<HistoryCatalog> GetHistoryCatalogAsync(long from, long to, CancellationToken ct)
            => Task.FromResult(new HistoryCatalog(1000, [], ["Process.CpuPercent", "Other"]));

        public Task<HistorySeries> GetHistoryAsync(long from, long to, int points, IReadOnlyList<string> metrics, CancellationToken ct)
        {
            Queries.Add(metrics.Count);
            return Task.FromResult(new HistorySeries(from, to, 1, [1], [.. metrics.Select(static m => new HistoryMetric(m, [1], [1]))]));
        }
    }
}
