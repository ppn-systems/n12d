// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics;
using Microsoft.Playwright;
using Nalix.Dashboard.E2E.Tests.TestSupport;
using static Microsoft.Playwright.Assertions;

namespace Nalix.Dashboard.E2E.Tests;

public sealed class NotificationTests(TestBed bed) : BrowserTest(bed)
{
    private static readonly TimeSpan s_limit = TimeSpan.FromMilliseconds(3 * TestBed.StepTimeoutMs);

    // Playwright keeps every tab visible, so the page is only told that it is hidden.
    private const string PretendVisibility =
        """
        (() => {
          let hidden = false;
          Object.defineProperty(document, "hidden", { get: () => hidden });
          window.e2eHide = value => { hidden = value; document.dispatchEvent(new Event("visibilitychange")); };
        })();
        """;

    private const string ReadTitles =
        "async () => (await (await navigator.serviceWorker.ready).getNotifications()).map(shown => shown.title).join()";

    [Fact]
    public async Task Switch_is_off_until_the_user_turns_it_on_and_survives_a_reload()
    {
        DashboardPage page = await NewPageAsync();
        await page.Tab.Context.GrantPermissionsAsync(["notifications"]);
        await page.OpenAsync();
        await page.ConnectAsync(Bed.Server);
        await page.OpenSettingsAsync();
        await Expect(SWITCH(page)).ToHaveAttributeAsync("aria-checked", "false");

        await SWITCH(page).ClickAsync();
        await Expect(SWITCH(page)).ToHaveAttributeAsync("aria-checked", "true");
        await page.Tab.ReloadAsync();
        await Expect(SWITCH(page)).ToHaveAttributeAsync("aria-checked", "true");
        AssertNone(page.Errors);
    }

    [Fact]
    public async Task Lost_connection_is_told_while_hidden_and_cleared_when_the_user_is_back()
    {
        await using FakeServerProcess server = await FakeServerProcess.StartAsync();
        DashboardPage page = await NewPageAsync();
        await page.Tab.Context.GrantPermissionsAsync(["notifications"]);
        await page.Tab.AddInitScriptAsync(PretendVisibility);
        await page.OpenAsync();
        await page.ConnectAsync(server);
        await page.OpenSettingsAsync();
        await SWITCH(page).ClickAsync();
        await Expect(SWITCH(page)).ToHaveAttributeAsync("aria-checked", "true");
        await page.ExpectKeptOnDeviceAsync();

        await page.Tab.EvaluateAsync("() => window.e2eHide(true)");
        await server.KillAsync();
        await EXPECT_SHOWN(page, "Connection lost");

        // The same notification says when it is over.
        await server.RestartAsync();
        await page.Tab.GetByRole(AriaRole.Button, new() { Name = "Try again" }).ClickAsync();
        await EXPECT_SHOWN(page, "Connected again");

        await page.Tab.EvaluateAsync("() => window.e2eHide(false)");
        await EXPECT_SHOWN(page, string.Empty);
    }

    private static ILocator SWITCH(DashboardPage page) => page.Main.GetByRole(AriaRole.Switch, new() { Name = "Notify me about serious problems" });

    // It takes the 30 seconds that a connection has to stay lost, and then the next attempt to reconnect. Asked from here,
    // because the browser would take the promise of an answer for the answer.
    private static async Task EXPECT_SHOWN(DashboardPage page, string titles)
    {
        long started = Stopwatch.GetTimestamp();
        string shown;
        while ((shown = await page.Tab.EvaluateAsync<string>(ReadTitles)) != titles)
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < s_limit, $"Expected the notification '{titles}', but there is '{shown}'.");
            await Task.Delay(200);
        }
    }
}
