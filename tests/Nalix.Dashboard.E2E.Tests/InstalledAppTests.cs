// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text.Json;
using Microsoft.Playwright;
using Nalix.Dashboard.E2E.Tests.TestSupport;
using static Microsoft.Playwright.Assertions;

namespace Nalix.Dashboard.E2E.Tests;

public sealed class InstalledAppTests(TestBed bed) : BrowserTest(bed)
{
    private const string NextPage = $"meta[name='{SiteServer.NextMarker}']";

    [Fact]
    public async Task Manifest_has_no_errors_and_the_app_can_be_installed()
    {
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await Expect(page.ConnectButton).ToBeVisibleAsync();

        ICDPSession browser = await page.Tab.Context.NewCDPSessionAsync(page.Tab);
        JsonElement manifest = (await browser.SendAsync("Page.getAppManifest"))!.Value;
        Assert.EndsWith("/manifest.json", manifest.GetProperty("url").GetString(), StringComparison.Ordinal);
        Assert.Empty(manifest.GetProperty("errors").EnumerateArray().Select(static error => error.ToString()));

        // A test runs in a private window, the one thing that is allowed to stand in the way.
        JsonElement installability = (await browser.SendAsync("Page.getInstallabilityErrors"))!.Value;
        string[] errors = [.. installability.GetProperty("installabilityErrors").EnumerateArray().Select(static error => error.GetProperty("errorId").GetString()!)];
        Assert.Equal(["in-incognito"], errors);

        // The browser checks one icon; the others, the shortcuts' and the screenshots must exist in the size promised too.
        string[] pictures = await page.Tab.EvaluateAsync<string[]>(
            """
            async () => {
              const manifest = await (await fetch("manifest.json")).json();
              const pictures = [...manifest.icons, ...manifest.shortcuts.flatMap(shortcut => shortcut.icons), ...manifest.screenshots];
              const wrong = [];
              for (const { src, sizes } of pictures) {
                const image = new Image();
                image.src = src;
                const loaded = await image.decode().then(() => true, () => false);
                const size = `${image.naturalWidth}x${image.naturalHeight}`;
                if (!loaded || (sizes !== "any" && sizes !== size)) wrong.push(`${src}: ${loaded ? size : "not a picture"}`);
              }
              return pictures.length ? wrong : ["no pictures"];
            }
            """);
        AssertNone(pictures);
    }

    [Fact]
    public async Task Install_prompt_shows_the_button_and_the_button_shows_the_prompt()
    {
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await Expect(page.ConnectButton).ToBeVisibleAsync();
        ILocator install = page.Tab.GetByRole(AriaRole.Button, new() { Name = "Install app" });
        await Expect(install).ToHaveCountAsync(0);

        // Private windows get no real prompt, so the browser's event is made here.
        bool kept = await page.Tab.EvaluateAsync<bool>(
            """
            () => {
              const event = new Event("beforeinstallprompt", { cancelable: true });
              event.prompt = async () => { window.e2ePrompted = true; };
              window.dispatchEvent(event);
              return event.defaultPrevented;
            }
            """);
        Assert.True(kept, "The browser would show its own prompt at once.");
        await install.ClickAsync();

        await Expect(install).ToHaveCountAsync(0);
        Assert.True(await page.Tab.EvaluateAsync<bool>("() => window.e2ePrompted === true"));
        AssertNone(page.Errors);
    }

    [Fact]
    public async Task Second_visit_works_without_the_site()
    {
        await using SiteServer site = await SiteServer.StartAsync();
        DashboardPage page = await NewPageAsync(site);
        await page.OpenAsync();
        await page.ExpectKeptOnDeviceAsync();

        await site.StopAsync();
        await page.Tab.Context.SetOfflineAsync(true);
        await page.OpenAsync();
        await Expect(page.ConnectButton).ToBeVisibleAsync();

        // An address inside the app, which is no file in the cache.
        await page.OpenAsync("/diagnostics");
        await Expect(page.ConnectButton).ToBeVisibleAsync();

        // The Nalix server can be reached again, the site still cannot.
        await page.Tab.Context.SetOfflineAsync(false);
        await page.ConnectAsync(Bed.Server);
        await Expect(page.Main.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Diagnostics");
    }

    [Fact]
    public async Task New_version_is_offered_while_the_dashboard_is_open()
    {
        await using SiteServer site = await SiteServer.StartAsync();
        DashboardPage page = await NewPageAsync(site);
        await page.OpenAsync();
        await page.ConnectAsync(Bed.Server);
        await page.ExpectKeptOnDeviceAsync();
        await Expect(page.UpdateNotice).ToHaveCountAsync(0);

        await site.PublishNextAsync();
        await RETURN_TO_TAB(page);
        await Expect(page.UpdateNotice).ToBeVisibleAsync();

        // Nothing reloads before the user says so.
        await Expect(page.Tab.Locator(NextPage)).ToHaveCountAsync(0);
        await page.UpdateNotice.GetByRole(AriaRole.Button, new() { Name = "Reload" }).ClickAsync();

        await Expect(page.Tab.Locator(NextPage)).ToHaveCountAsync(1);
        await page.ExpectLiveAsync();
        await Expect(page.UpdateNotice).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task New_version_takes_over_at_once_on_the_connect_screen()
    {
        await using SiteServer site = await SiteServer.StartAsync();
        DashboardPage page = await NewPageAsync(site);
        await page.OpenAsync();
        await Expect(page.ConnectButton).ToBeVisibleAsync();
        await page.ExpectKeptOnDeviceAsync();

        await site.PublishNextAsync();
        await RETURN_TO_TAB(page);

        await Expect(page.Tab.Locator(NextPage)).ToHaveCountAsync(1);
        await Expect(page.ConnectButton).ToBeVisibleAsync();
    }

    // The app looks for a new version when its tab is shown again; a test's tab is never hidden.
    private static Task RETURN_TO_TAB(DashboardPage page) =>
        page.Tab.EvaluateAsync("() => { document.dispatchEvent(new Event('visibilitychange')); }");
}
