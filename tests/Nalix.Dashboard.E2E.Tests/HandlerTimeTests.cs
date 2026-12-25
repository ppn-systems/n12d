// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Nalix.Dashboard.E2E.Tests.TestSupport;
using static Microsoft.Playwright.Assertions;

namespace Nalix.Dashboard.E2E.Tests;

/// <summary>
/// How long the handlers take, from a server that says so, from an older one, and when nothing ran lately.
/// </summary>
public sealed class HandlerTimeTests(TestBed bed) : BrowserTest(bed)
{
    private static readonly string[] s_percentiles =
    [
        "Dispatch.PipelineMetrics.P50TimeMs",
        "Dispatch.PipelineMetrics.P95TimeMs",
        "Dispatch.PipelineMetrics.P99TimeMs",
    ];

    private static readonly string[] s_noPercentiles = [.. s_percentiles.Select(static path => path + "=null")];

    [Fact]
    public async Task Overview_and_dispatch_page_show_the_percentiles_and_the_handlers()
    {
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await page.ConnectAsync(Bed.Server);
        await Expect(page.Lane("Dispatch queue")).ToContainTextAsync("P95 12 ms");

        await OPEN_DISPATCH(page);
        ILocator time = page.Lane("Handler time");
        await Expect(time).ToContainTextAsync(new Regex(@"Handler time \(P95\)\s*12 ms"));
        await Expect(time).ToContainTextAsync("P50 0.21 ms");
        await Expect(time).ToContainTextAsync("P99 31 ms");
        await Expect(time).ToContainTextAsync("over the last 1m 30s");
        await Expect(page.Lane("Timeouts")).ToBeVisibleAsync();

        // The order of the server: the largest total time first. A dotted name shows its method over its controller.
        ILocator rows = page.Main.GetByRole(AriaRole.Table, new() { Name = "Handlers" }).GetByRole(AriaRole.Row);
        await Expect(rows.Nth(1)).ToContainTextAsync(new Regex("Move.*MovementController.*0x0102"));
        await Expect(rows.Nth(2).Locator(".ui-notable")).ToHaveTextAsync(["3", "1"]);
        AssertNone(page.Errors);
    }

    [Fact]
    public async Task An_older_server_keeps_the_average_and_has_no_empty_lane()
    {
        await using FakeServerProcess server = await FakeServerProcess.StartAsync(without:
        [
            .. s_percentiles,
            "Dispatch.PipelineMetrics.WindowSeconds",
            "Dispatch.PipelineMetrics.HandlerErrors",
            "Dispatch.PipelineMetrics.Timeouts",
            "Dispatch.PipelineMetrics.Denied",
            "Dispatch.Handlers",
        ]);
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await page.ConnectAsync(server);
        await Expect(page.Lane("Dispatch queue")).ToContainTextAsync("avg since start 0.42 ms");

        await OPEN_DISPATCH(page);
        await Expect(page.Lane("Packets handled")).ToBeVisibleAsync();
        await Expect(page.Lane("Handler time")).ToHaveCountAsync(0);
        await Expect(page.Lane("Timeouts")).ToHaveCountAsync(0);
        AssertNone(page.Errors);
    }

    [Fact]
    public async Task Without_a_packet_lately_the_percentiles_are_a_dash()
    {
        await using FakeServerProcess server = await FakeServerProcess.StartAsync(values:
            [.. s_noPercentiles, "Dispatch.PipelineMetrics.WindowSeconds=67"]);
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await page.ConnectAsync(server);
        await Expect(page.Lane("Dispatch queue")).ToContainTextAsync("P95 —");

        await OPEN_DISPATCH(page);
        ILocator time = page.Lane("Handler time");
        await Expect(time).ToContainTextAsync(new Regex(@"Handler time \(P95\)\s*—"));
        await Expect(time).ToContainTextAsync("P50 —");
        await Expect(time).ToContainTextAsync("P99 —");
        await Expect(time).ToContainTextAsync("over the last 1m 7s");
        AssertNone(page.Errors);
    }

    // The samples kept end with the last number there was, which must not pass for the present.
    [Fact]
    public async Task A_percentile_that_was_a_number_and_is_null_now_is_a_dash()
    {
        await using FakeServerProcess server = await FakeServerProcess.StartAsync();
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await page.ConnectAsync(server);
        await Expect(page.Lane("Dispatch queue")).ToContainTextAsync("P95 12 ms");
        await OPEN_DISPATCH(page);
        await Expect(page.Lane("Handler time")).ToContainTextAsync(new Regex(@"\(P95\)\s*12 ms"));

        server.Values = s_noPercentiles;
        await server.RestartAsync();

        await Expect(page.Lane("Handler time")).ToContainTextAsync(new Regex(@"\(P95\)\s*—"));
        await page.Tab.GetByRole(AriaRole.Navigation, new() { Name = page.Words.Areas, Exact = true }).GetByRole(AriaRole.Link, new() { Name = "Overview" }).ClickAsync();
        await Expect(page.Lane("Dispatch queue")).ToContainTextAsync("P95 —");
    }

    [Fact]
    public async Task On_a_phone_only_the_table_of_the_handlers_scrolls_sideways()
    {
        DashboardPage page = await NewPageAsync(width: 390);
        await page.OpenAsync("/section/dispatch");
        await page.ConnectAsync(Bed.Server);

        ILocator table = page.Main.GetByRole(AriaRole.Table, new() { Name = "Handlers" });
        await Expect(table).ToBeVisibleAsync();
        Assert.True(await table.EvaluateAsync<bool>("t => t.parentElement.scrollWidth > t.parentElement.clientWidth"), "the table scrolls in its own box");
        AssertNone(await page.FindOverflowAsync());
        AssertNone(page.Errors);
    }

    // Through the navigation, so that the samples taken so far are kept.
    private static async Task OPEN_DISPATCH(DashboardPage page)
    {
        await page.Tab.GetByRole(AriaRole.Navigation, new() { Name = page.Words.Areas, Exact = true }).GetByRole(AriaRole.Link, new() { Name = "Network" }).ClickAsync();
        await page.Tab.Locator("nav a[href='section/dispatch']").Last.ClickAsync();
        await Expect(page.Main.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Dispatch");
    }
}
