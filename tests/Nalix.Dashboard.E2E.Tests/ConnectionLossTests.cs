// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.Playwright;
using Nalix.Dashboard.E2E.Tests.TestSupport;
using static Microsoft.Playwright.Assertions;

namespace Nalix.Dashboard.E2E.Tests;

public sealed class ConnectionLossTests(TestBed bed) : BrowserTest(bed)
{
    // Lets a test stop the page's timers, and with them the automatic reconnect: what happens then is due to the
    // button. Work without a delay goes on. A timer is held when it fires, not when it is set, because the .NET runtime
    // sets one for every second of the next six minutes, and each of them would start the reconnect.
    private const string HoldTimers =
        """
        (() => {
          const { setTimeout, clearTimeout } = window;
          const held = new Map();
          let holding = false;
          window.setTimeout = (run, delay, ...args) => {
            if (!(delay > 0)) return setTimeout(run, delay, ...args);
            const id = setTimeout(() => holding ? held.set(id, () => run(...args)) : run(...args), delay);
            return id;
          };
          window.clearTimeout = id => { held.delete(id); clearTimeout(id); };
          window.e2eTimers = {
            hold() { holding = true; },
            release() { holding = false; for (const run of held.values()) setTimeout(run); held.clear(); }
          };
        })();
        """;

    [Fact]
    public async Task Lost_connection_shows_a_banner_and_try_again_reconnects()
    {
        await using FakeServerProcess server = await FakeServerProcess.StartAsync();
        DashboardPage page = await NewPageAsync();
        await page.Tab.AddInitScriptAsync(HoldTimers);
        await page.OpenAsync();
        await page.ConnectAsync(server);
        int sockets = page.Sockets;

        await page.Tab.EvaluateAsync("() => window.e2eTimers.hold()");
        await server.KillAsync();
        ILocator banner = page.Tab.GetByRole(AriaRole.Status).Filter(new() { HasText = "Reconnecting…" });
        ILocator again = banner.GetByRole(AriaRole.Button, new() { Name = "Try again" });
        await Expect(again).ToBeVisibleAsync();
        await Expect(page.Status("Reconnecting")).ToBeVisibleAsync();

        // What was measured stays on screen.
        await Expect(page.Lane("Connections")).ToContainTextAsync("1,284");

        await server.RestartAsync();
        Assert.Equal(sockets, page.Sockets);
        _ = await page.Tab.RunAndWaitForWebSocketAsync(() => again.ClickAsync());
        await page.Tab.EvaluateAsync("() => window.e2eTimers.release()");

        await page.ExpectLiveAsync();
        await Expect(banner).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Lost_connection_comes_back_by_itself()
    {
        await using FakeServerProcess server = await FakeServerProcess.StartAsync();
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await page.ConnectAsync(server);

        await server.KillAsync();
        await Expect(page.Status("Live")).ToHaveCountAsync(0);
        await server.RestartAsync();

        await page.ExpectLiveAsync();
    }
}
