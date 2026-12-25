// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Nalix.Dashboard.E2E.Tests.TestSupport;
using static Microsoft.Playwright.Assertions;

namespace Nalix.Dashboard.E2E.Tests;

/// <summary>
/// What the server no longer reports must not stay on screen as if it did.
/// </summary>
public sealed class StaleValuesTests(TestBed bed) : BrowserTest(bed)
{
    [Fact]
    public async Task A_section_the_restarted_server_does_not_have_is_said_to_be_missing()
    {
        await using FakeServerProcess server = await FakeServerProcess.StartAsync();
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync("/section/sessions");
        await page.ConnectAsync(server);
        ILocator missing = page.Main.GetByText("The server does not register this component");
        await Expect(page.Lane("Stored sessions")).ToBeVisibleAsync();

        server.Without = ["Sessions"];
        await server.RestartAsync();

        await Expect(missing).ToBeVisibleAsync();
        await Expect(page.Lane("Stored sessions")).ToHaveCountAsync(0);
        await page.Tab.GetByRole(AriaRole.Navigation, new() { Name = page.Words.Areas, Exact = true }).GetByRole(AriaRole.Link, new() { Name = "Overview" }).ClickAsync();
        await Expect(page.Lane("Connections")).ToContainTextAsync("1,284");
        await page.ExpectLiveAsync();
    }

    [Fact]
    public async Task A_value_that_is_null_now_is_a_dash_and_its_curve_stays()
    {
        await using FakeServerProcess server = await FakeServerProcess.StartAsync();
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await page.ConnectAsync(server);
        await page.OpenMetricAsync("Connections");
        ILocator tile = page.Main.Locator(".uistat").Filter(new() { HasText = "Latest" }).Locator(".uistat__value");
        ILocator legend = page.Main.Locator(".uilc__legend-value").First;
        await Expect(tile).ToHaveTextAsync("1,284");
        await Expect(legend).ToHaveTextAsync("1,284");

        await page.Main.GetByRole(AriaRole.Button, new() { Name = "Set a limit" }).ClickAsync();
        await page.Main.GetByLabel("Limit", new() { Exact = true }).FillAsync("100");
        await page.Main.GetByLabel("For at least").SelectOptionAsync("5");
        await page.Main.GetByRole(AriaRole.Button, new() { Name = "Set a limit" }).ClickAsync();
        ILocator finding = page.Main.Locator(".finding").Filter(new() { HasText = "above the limit of 100" });
        await Expect(finding).ToContainTextAsync("1,284, above the limit of 100 for the last");

        server.Values = ["Connections.TotalConnections=null", "Process.ManagedHeapBytes=null"];
        await server.RestartAsync();

        await Expect(tile).ToHaveTextAsync("—");
        await Expect(legend).ToHaveTextAsync("—");
        await Expect(page.Main.Locator(".uilc__line")).ToHaveAttributeAsync("d", new Regex("^M"));

        // No new number comes, and still the card moves on: the breach is over, from one time to another.
        await Expect(finding).ToContainTextAsync("Was above the limit of 100");
        await Expect(finding.Locator(".finding-time")).ToContainTextAsync("–");

        await page.Tab.GetByRole(AriaRole.Navigation, new() { Name = page.Words.Areas, Exact = true }).GetByRole(AriaRole.Link, new() { Name = "Overview" }).ClickAsync();
        await Expect(page.Lane("Connections")).ToContainTextAsync("—");

        // The second line of a lane stops as well: its number is a dash, and so is what is read at the right edge.
        ILocator memory = page.Lane("Memory");
        await Expect(memory).ToContainTextAsync(new Regex(@"managed heap\s*—"));
        ILocator plot = page.Main.Locator(".uilanes__lane").Filter(new() { Has = page.Tab.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Memory\\b") }) }).Locator("[data-plot]");
        LocatorBoundingBoxResult box = (await plot.BoundingBoxAsync())!;
        await plot.HoverAsync(new() { Position = new() { X = box.Width - 1, Y = box.Height / 2 } });
        await Expect(memory).ToContainTextAsync(new Regex(@"managed heap\s*—"));
        await Expect(memory).Not.ToContainTextAsync(new Regex(@"Memory\s*—"));
        await page.Tab.Mouse.MoveAsync(0, 0);

        await page.Lane("Connections").ClickAsync();
        server.Values = [];
        await server.RestartAsync();

        await Expect(tile).ToHaveTextAsync("1,284");
        await Expect(legend).ToHaveTextAsync("1,284");
        AssertNone([.. page.Errors.Where(static error => !error.Contains("WebSocket", StringComparison.OrdinalIgnoreCase))]);
    }
}
