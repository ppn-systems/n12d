// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.History;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.History;
using Nalix.Dashboard.Tests.TestSupport;

namespace Nalix.Dashboard.Tests.Application.History;

/// <summary>
/// Tests for HistoryExplorer.
/// </summary>
public sealed class HistoryExplorerTests
{
    [Test]
    public void Refresh_PreselectsKnownMetricsAndLoadsThem()
    {
        FakeReader reader = new();
        using HistoryExplorer explorer = Loaded(reader);
        Check.Equal("Process.CpuPercent", string.Join(',', explorer.Selected));
        Check.Equal(1, reader.Queries.Count);
        Check.True(explorer.Find("Process.CpuPercent") is not null, "series kept");
    }

    [Test]
    public void Toggle_Burst_SendsOneRequest_AndStopsAtTheLimit()
    {
        FakeReader reader = new();
        using HistoryExplorer explorer = Loaded(reader);
        for (int i = 0; i < 9; i++)
        {
            explorer.Toggle("x" + i);
        }

        Check.Equal(HistoryExplorer.MaxSelected, explorer.Selected.Count);
        Check.True(SpinWait.SpinUntil(() => reader.Queries.Count == 2, 5000), "one debounced request");
        Check.Equal(HistoryExplorer.MaxSelected, reader.Queries[1]);
    }

    [Test]
    public void SetRange_Invalid_ExplainsAndDoesNotAsk()
    {
        FakeReader reader = new();
        using HistoryExplorer explorer = Loaded(reader);
        explorer.SetRange(HistoryRange.Between(null, null));
        Check.True(SpinWait.SpinUntil(() => explorer.RangeError is not null, 5000), "says why");
        Check.Equal(1, reader.Queries.Count);
    }

    private static HistoryExplorer Loaded(FakeReader reader)
    {
        HistoryExplorer explorer = new(reader);
        explorer.RefreshAsync().GetAwaiter().GetResult();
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
