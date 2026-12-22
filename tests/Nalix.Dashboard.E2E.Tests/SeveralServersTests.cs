// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Nalix.Dashboard.E2E.Tests.TestSupport;
using static Microsoft.Playwright.Assertions;

namespace Nalix.Dashboard.E2E.Tests;

public sealed class SeveralServersTests(TestBed bed) : BrowserTest(bed)
{
    private const string Metric = "Connections.TotalConnections";

    [Fact]
    public async Task Switching_servers_never_mixes_their_data()
    {
        await using FakeServerProcess second = await FakeServerProcess.StartAsync(connections: 77);
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync("/metric?p=" + Metric);
        await page.ConnectAsync(Bed.Server);
        await EXPECT_ONLY(page, "1,284");

        await page.AddServerAsync();
        await page.Tab.Locator("#name").FillAsync("Second");
        await page.ConnectAsync(second);
        await EXPECT_ONLY(page, "77");
        await Expect(page.Tab.GetByRole(AriaRole.Banner)).ToContainTextAsync("Second");

        // Both keys are known by now: one tap each.
        await page.SwitchServerAsync(Bed.Server);
        await EXPECT_ONLY(page, "1,284");
        await page.SwitchServerAsync(second);
        await EXPECT_ONLY(page, "77");

        // The server used last is the one a reload opens.
        await page.Tab.ReloadAsync();
        await page.ExpectLiveAsync();
        await EXPECT_ONLY(page, "77");
        AssertNone(page.Errors);
    }

    // The value of each server never changes, so one sample of the other one shows in the minimum or the maximum.
    private static async Task EXPECT_ONLY(DashboardPage page, string value)
    {
        await Expect(page.Main.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Connections");
        await page.ExpectMoreSamplesThanAsync(1);
        foreach (string label in (string[])["Latest", "Minimum", "Maximum"])
        {
            await Expect(page.Main.Locator(".uistat").Filter(new() { HasText = label })).ToHaveTextAsync(new Regex($@"^\s*{label}\s*{value}\s*$"));
        }
    }
}
