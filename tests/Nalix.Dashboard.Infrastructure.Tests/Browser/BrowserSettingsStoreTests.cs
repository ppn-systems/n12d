// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.JSInterop;
using Nalix.Dashboard.Application.Settings;
using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Infrastructure.Browser;

namespace Nalix.Dashboard.Infrastructure.Tests.Browser;

/// <summary>
/// Tests for BrowserSettingsStore: what it stores must come back, also from an older or a newer version.
/// </summary>
public sealed class BrowserSettingsStoreTests
{
    [Fact]
    public async Task Rules_ComeBackAsTheyWereSaved()
    {
        MetricRule[] rules =
        [
            new("Process.WorkingSetBytes", RuleDirection.Above, 1.5 * 1024 * 1024 * 1024, 60, FindingSeverity.Critical),
            new("Dispatch.MiddlewareMetrics[Auth \"x\"].Rate", RuleDirection.Below, -0.1, 0, FindingSeverity.Warning, Enabled: false),
        ];
        FakeStorage storage = new();
        await new BrowserSettingsStore(storage).SaveAsync(new DashboardSettings { IntervalMs = 2000, Rules = rules });

        DashboardSettings loaded = await new BrowserSettingsStore(storage).LoadAsync();
        Assert.Equal(rules, loaded.Rules);
        Assert.Equal(2000, loaded.IntervalMs);
    }

    [Fact]
    public async Task SettingsFromBeforeRulesExisted_LoadWithNone()
    {
        DashboardSettings loaded = await LoadAsync("""{"intervalMs":2000,"theme":"dark"}""");
        Assert.Equal((2000, "dark"), (loaded.IntervalMs, loaded.Theme));
        Assert.Empty(loaded.Normalize().Rules);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("7")]
    [InlineData("\"x\"")]
    [InlineData("{\"metric\":\"a\"}")]
    public async Task RulesThatAreNoList_DoNotCostTheOtherSettings(string rules)
    {
        DashboardSettings loaded = await LoadAsync($$"""{"rules":{{rules}},"intervalMs":2000}""");
        Assert.Equal(2000, loaded.IntervalMs);
        Assert.Empty(loaded.Rules);
    }

    [Fact]
    public async Task DamagedAndUnknownRules_AreSkippedOneByOne()
    {
        DashboardSettings loaded = await LoadAsync("""
            {"rules":[
                null, 5, {}, [],
                {"metric":"a","direction":"Sideways","limit":1},
                {"metric":"a","direction":"Above","limit":"80"},
                {"metric":"a","direction":"Above","limit":1e999},
                {"metric":"a","direction":"Above","limit":80,"holdSeconds":99999},
                {"metric":"a","direction":"Above","limit":80,"severity":"Info"},
                {"metric":"b","direction":"Below","limit":3,"addedLater":{"x":1}}
            ],"intervalMs":2000}
            """);

        Assert.Equal([new MetricRule("b", RuleDirection.Below, 3)], loaded.Rules);
        Assert.Equal(2000, loaded.IntervalMs);
    }

    private static async Task<DashboardSettings> LoadAsync(string json)
    {
        FakeStorage storage = new() { Json = json };
        return await new BrowserSettingsStore(storage).LoadAsync();
    }

    private sealed class FakeStorage : IJSRuntime
    {
        public string? Json { get; set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            if (identifier == "n12d.storage.get")
            {
                return ValueTask.FromResult((TValue)(object)Json!);
            }

            Assert.Equal("n12d.storage.set", identifier);
            Json = (string?)args![2];
            return ValueTask.FromResult(default(TValue)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);
    }
}
