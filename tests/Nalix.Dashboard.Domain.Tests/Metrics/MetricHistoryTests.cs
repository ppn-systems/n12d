// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.TestKit;

namespace Nalix.Dashboard.Domain.Tests.Metrics;

/// <summary>
/// Tests for <see cref="MetricHistory"/>.
/// </summary>
public sealed class MetricHistoryTests
{
    [Fact]
    public void Record_NestedPayload_FlattensLeavesAndKeysArrayItems()
    {
        MetricHistory history = new(10);
        history.Record(ReportFixtures.Snapshot(1000, """{"Dispatch":{"PipelineMetrics":{"TotalErrors":3},"MiddlewareMetrics":[{"Type":"Auth","TotalExecutions":7},{"TotalExecutions":9}]}}"""));

        Assert.Equal(3, history.Get("Dispatch.PipelineMetrics.TotalErrors")!.Latest, 0);
        Assert.Equal(7, history.Get("Dispatch.MiddlewareMetrics[Auth].TotalExecutions")!.Latest, 0);
        Assert.Equal(9, history.Get("Dispatch.MiddlewareMetrics[1].TotalExecutions")!.Latest, 0);
        Assert.Equal(12.5, history.Get(MetricPaths.RoundTripMs)!.Latest, 0);
    }

    [Fact]
    public void Record_TwoSamples_DerivesCpuAndAllocationRate()
    {
        MetricHistory history = new(10);
        history.Record(ReportFixtures.Snapshot(10_000, """{"Process":{"CpuTimeMs":1000,"ProcessorCount":4,"TotalAllocatedBytes":0,"Gen0Collections":1,"Gen1Collections":0,"Gen2Collections":0}}"""));
        history.Record(ReportFixtures.Snapshot(11_000, """{"Process":{"CpuTimeMs":3000,"ProcessorCount":4,"TotalAllocatedBytes":5000,"Gen0Collections":3,"Gen1Collections":1,"Gen2Collections":0}}"""));

        // 2000 ms of CPU over 1000 ms wall on 4 cores = 50 %.
        Assert.Equal(50, history.Get(MetricPaths.CpuPercent)!.Latest, 1e-9);
        Assert.Equal(5000, history.Get(MetricPaths.AllocationBytesPerSecond)!.Latest, 1e-9);
        // The one collection of generation 1 is among the two of generation 0.
        Assert.Equal(2, history.Get(MetricPaths.GcPerSecond)!.Latest, 1e-9);
    }

    [Fact]
    public void Record_WithoutTheOlderGenerations_StillCountsCollections()
    {
        MetricHistory history = new(10);
        history.Record(ReportFixtures.Snapshot(10_000, """{"Process":{"Gen0Collections":1}}"""));
        history.Record(ReportFixtures.Snapshot(11_000, """{"Process":{"Gen0Collections":4}}"""));

        Assert.Equal(3, history.Get(MetricPaths.GcPerSecond)!.Latest, 1e-9);
    }

    [Fact]
    public void Record_AfterAVeryLongList_StillRecordsASectionOpenedLater()
    {
        MetricHistory history = new(10);
        history.Record(ReportFixtures.Snapshot(1000, List("ObjectPools", "Pools", 1300, "\"PoolCount\":1300")));
        history.Record(ReportFixtures.Snapshot(2000, """{"Sessions":{"TotalStoresAttempted":4}}"""));

        Assert.Equal(1300, history.Get("ObjectPools.PoolCount")!.Latest, 0);
        Assert.Equal(4, history.Get("Sessions.TotalStoresAttempted")?.Latest ?? double.NaN, 0);
    }

    [Fact]
    public void Record_LongList_KeepsOnlyTheFollowedItem()
    {
        const string Followed = "ObjectPools.Pools[Pool900].Gets";
        MetricHistory history = new(10);
        string json = List("ObjectPools", "Pools", 1300, "\"PoolCount\":1300");
        history.Record(ReportFixtures.Snapshot(1000, json));
        Assert.Null(history.Get(Followed));
        Assert.Equal(3, history.Count);

        history.Follow(Followed);
        history.Follow("ObjectPools.Pools[Pool900].Hits");
        history.Record(ReportFixtures.Snapshot(2000, json));

        // The whole item is kept, once per sample, and nothing of its neighbours (Pool9, Pool90, Pool901).
        Assert.Equal(1, history.Get(Followed)!.Count);
        Assert.Equal(900, history.Get(Followed)!.Latest, 0);
        Assert.Equal(1, history.Get("ObjectPools.Pools[Pool900].Hits")!.Count);
        Assert.Equal(7, history.Count);
        Assert.True(history.IsOnRequest(Followed), "says why there is nothing older");
        Assert.False(history.IsOnRequest("ObjectPools.PoolCount"), "a value outside the list is always kept");
    }

    [Fact]
    public void Record_ShortList_KeepsEveryItem()
    {
        MetricHistory history = new(10);
        history.Record(ReportFixtures.Snapshot(1000, List("ObjectPools", "Pools", MetricHistory.LongList, "\"PoolCount\":1")));
        Assert.Equal(31, history.Get("ObjectPools.Pools[Pool31].Gets")!.Latest, 0);
        Assert.False(history.IsOnRequest("ObjectPools.Pools[Pool31].Gets"), "kept anyway");
    }

    [Fact]
    public void Record_LongGroupOfObjects_IsAListToo()
    {
        MetricHistory history = new(10);
        string groups = string.Join(',', Enumerable.Range(0, 100).Select(static i => "\"g" + i + "\":{\"Running\":" + i + "}"));
        history.Follow("Tasks.WorkersByGroup.g42.Running");
        history.Record(ReportFixtures.Snapshot(1000, "{\"Tasks\":{\"WorkersByGroup\":{\"Total\":7," + groups + "}}}"));

        Assert.Equal(7, history.Get("Tasks.WorkersByGroup.Total")!.Latest, 0);
        Assert.Equal(42, history.Get("Tasks.WorkersByGroup.g42.Running")!.Latest, 0);
        Assert.Null(history.Get("Tasks.WorkersByGroup.g4.Running"));
    }

    [Fact]
    public void Record_ItemsThatComeAndGo_StayBoundedAndTheNewestAreKept()
    {
        MetricHistory history = new(2);
        for (int i = 0; i < 2000; i++)
        {
            string items = string.Join(',', Enumerable.Range(0, 8).Select(n => "{\"Id\":\"c" + (i * 8 + n) + "\",\"Sent\":1}"));
            history.Record(ReportFixtures.Snapshot(1000 + i, "{\"Connections\":{\"TotalConnections\":8,\"Items\":[" + items + "]}}"));
        }

        Assert.InRange(history.Count, 8, 2100);
        Assert.NotNull(history.Get("Connections.Items[c15999].Sent"));
        Assert.Equal(2, history.Get("Connections.TotalConnections")!.Count);
    }

    [Fact]
    public void Replacing_GoesOnFollowing()
    {
        MetricHistory first = new(10);
        first.Follow("ObjectPools.Pools[Pool900].Gets");
        MetricHistory second = new(20, first);
        second.Record(ReportFixtures.Snapshot(1000, List("ObjectPools", "Pools", 1300, "\"PoolCount\":1300")));
        Assert.NotNull(second.Get("ObjectPools.Pools[Pool900].Gets"));
    }

    [Fact]
    public void Require_IsKeptWhateverIsFollowedUntilItIsNoLongerNamed()
    {
        const string Limited = "ObjectPools.Pools[Pool900].Gets";
        string json = List("ObjectPools", "Pools", 1300, "\"PoolCount\":1300");
        MetricHistory history = new(10);
        history.Require([Limited]);
        for (int i = 0; i < 40; i++)
        {
            history.Follow("ObjectPools.Pools[Pool" + i + "].Gets");
        }

        history.Record(ReportFixtures.Snapshot(1000, json));
        MetricHistory next = new(20, history);
        next.Record(ReportFixtures.Snapshot(2000, json));
        next.Require([]);
        next.Record(ReportFixtures.Snapshot(3000, json));

        Assert.Equal(1, history.Get(Limited)!.Count);
        Assert.Equal(1, next.Get(Limited)!.Count);
    }

    private static string List(string section, string list, int count, string scalars)
    {
        IEnumerable<string> items = Enumerable.Range(0, count).Select(static i => "{\"Type\":\"Pool" + i + "\",\"Gets\":" + i + ",\"Hits\":1,\"Misses\":2,\"Outstanding\":3}");
        return "{\"" + section + "\":{" + scalars + ",\"" + list + "\":[" + string.Join(',', items) + "]}}";
    }
}
