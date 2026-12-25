// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using Nalix.Dashboard.Controls.Localization;
using Nalix.Dashboard.Controls.Tables;
using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Controls.Tests.Tables;

/// <summary>
/// Renders <see cref="UiTable"/> to HTML.
/// </summary>
public sealed partial class UiTableTests
{
    [Fact]
    public async Task LongList_DrawsFewRowsAndTellsScreenReadersHowManyThereAre()
    {
        string html = await RenderAsync(1300);

        Assert.InRange(DrawnRow().Count(html), 12, 40);
        Assert.Contains("aria-rowcount=\"1301\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-rowindex=\"2\"", html, StringComparison.Ordinal);
        Assert.Contains("role=\"region\"", html, StringComparison.Ordinal);
        Assert.Contains("type=\"search\"", html, StringComparison.Ordinal);
        Assert.Contains(">OrderPacket0</span>", html, StringComparison.Ordinal);
        Assert.Contains("<small>Shop.Orders</small>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShortList_HasEveryRowAndNoSearch()
    {
        string html = await RenderAsync(5);

        Assert.Equal(5, DrawnRow().Count(html));
        Assert.DoesNotContain("aria-rowcount", html, StringComparison.Ordinal);
        Assert.DoesNotContain("type=\"search\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Columns_AreAsWideAsTheirContentAndTheLongestTextGivesWay()
    {
        string html = WebUtility.HtmlDecode(await RenderAsync(5));

        // "OrderPacket4" is wider than "Shop.Orders" in smaller letters; numbers need no more than their name.
        Assert.Contains("<col style=\"width: calc(clamp(min(12ch, var(--ui-table-text)), 100cqw - 6ch - 2 * var(--ui-table-pad), 12ch) + var(--ui-table-pad))\"", html, StringComparison.Ordinal);
        Assert.Contains("<col style=\"width: calc(6ch + var(--ui-table-pad))\"", html, StringComparison.Ordinal);
    }

    // What a tile marks, a cell marks too.
    [Fact]
    public async Task Cells_AreMarkedAsTheTilesAre()
    {
        ReportNode[] rows =
        [
            ReportNode.CreateObject("0", [ReportNode.CreateString("Name", "Move"), ReportNode.CreateNumber("HandlerErrors", 0), ReportNode.CreateNumber("Timeouts", 0)]),
            ReportNode.CreateObject("1", [ReportNode.CreateString("Name", "Cast"), ReportNode.CreateNumber("HandlerErrors", 3), ReportNode.CreateNumber("Timeouts", 0)]),
        ];

        string html = await RenderAsync(rows);

        Assert.Single(MarkedCell().Matches(html));
        Assert.Contains("<span class=\"ui-notable\">3</span>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Hits", 4)]
    [InlineData("Max capacity", 8)]
    [InlineData("Last access type", 11)]
    [InlineData("", 0)]
    public void HeadWidth_IsTheShortestThatFitsOnTwoLines(string name, int expected) =>
        Assert.Equal(expected, UiTableMeasure.HeadWidth(name));

    private static Task<string> RenderAsync(int count) => RenderAsync([.. Enumerable.Range(0, count).Select(static i => ReportNode.CreateObject("0",
        [ReportNode.CreateString("Type", "Shop.Orders.OrderPacket" + i), ReportNode.CreateNumber("Gets", i)]))]);

    private static async Task<string> RenderAsync(ReportNode[] rows)
    {
        ServiceCollection services = new();
        services.AddSingleton<UiLanguage>().AddSingleton<FieldNames>().AddSingleton<IJSRuntime, NoScript>();
        services.AddSingleton(typeof(IStringLocalizer<>), typeof(ResxStringLocalizer<>));
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using HtmlRenderer renderer = new(provider, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<UiTable>(ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(UiTable.Rows)] = rows,
            [nameof(UiTable.PathPrefix)] = "ObjectPools.Pools",
            [nameof(UiTable.Label)] = "Pools",
        }))).ToHtmlString());
    }

    [GeneratedRegex("<tr data-row=")]
    private static partial Regex DrawnRow();

    [GeneratedRegex("ui-notable")]
    private static partial Regex MarkedCell();

    private sealed class NoScript : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new NotSupportedException();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw new NotSupportedException();
    }
}
