// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.Playwright;
using Nalix.Dashboard.E2E.Tests.TestSupport;
using static Microsoft.Playwright.Assertions;

namespace Nalix.Dashboard.E2E.Tests;

public sealed class ConnectTests(TestBed bed) : BrowserTest(bed)
{
    [Theory]
    [InlineData("0123abcd")]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
    public async Task Malformed_key_is_refused_without_connecting(string key)
    {
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await page.SubmitAsync(Bed.Server.Port, key);

        await Expect(page.Tab.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Expected 64 hexadecimal characters.");
        Assert.Equal(0, page.Sockets);
    }

    [Fact]
    public async Task Wrong_key_is_rejected_and_the_right_one_then_connects()
    {
        string wrong = (Bed.Server.Key[0] == 'f' ? '0' : 'f') + Bed.Server.Key[1..];
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await page.SubmitAsync(Bed.Server.Port, wrong);

        await Expect(page.Tab.GetByRole(AriaRole.Alert)).ToHaveTextAsync("The access key was rejected.");
        await Expect(page.ConnectButton).ToBeEnabledAsync();

        await page.ConnectAsync(Bed.Server);
    }

    [Fact]
    public async Task Unreachable_server_is_named_as_the_reason()
    {
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await page.SubmitAsync(FakeServerProcess.FreePort(), Bed.Server.Key);

        await Expect(page.Tab.GetByRole(AriaRole.Alert)).ToHaveTextAsync("The server could not be reached.");
    }

    [Fact]
    public async Task Connecting_shows_live_values()
    {
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await page.ConnectAsync(Bed.Server);

        // The values of tests/Nalix.Dashboard.FakeServer/reports.json, as a user reads them.
        await Expect(page.Lane("Memory")).ToContainTextAsync("256.0 MiB");
        await Expect(page.Lane("Connections")).ToContainTextAsync("1,284");
        await Expect(page.Lane("Traffic out")).ToContainTextAsync("1.5 MiB/s");
        await Expect(page.Lane("CPU")).ToContainTextAsync("25.0%");
        await Expect(page.Main).ToContainTextAsync(".NET 10.0.16");

        // And they keep coming.
        await page.OpenMetricAsync("Memory");
        await page.ExpectMoreSamplesThanAsync(await page.ReadSamplesKeptAsync() + 1);
        AssertNone(page.Errors);
    }

    [Fact]
    public async Task Reload_reconnects_until_the_user_disconnects()
    {
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await page.ConnectAsync(Bed.Server);
        await page.Tab.ReloadAsync();
        await page.ExpectLiveAsync();

        await page.OpenMenuAsync();
        await page.Tab.GetByRole(AriaRole.Menuitem, new() { Name = "Disconnect" }).ClickAsync();
        await Expect(page.ConnectButton).ToBeVisibleAsync();
        await page.Tab.ReloadAsync();
        await Expect(page.ConnectButton).ToBeVisibleAsync();
        AssertNone(page.Errors);
    }
}
