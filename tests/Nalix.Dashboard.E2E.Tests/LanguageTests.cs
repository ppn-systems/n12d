// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.Playwright;
using Nalix.Dashboard.E2E.Tests.TestSupport;
using static Microsoft.Playwright.Assertions;

namespace Nalix.Dashboard.E2E.Tests;

public sealed class LanguageTests(TestBed bed) : BrowserTest(bed)
{
    [Fact]
    public async Task First_visit_is_in_English()
    {
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();

        await Expect(page.Tab.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("See inside your Nalix server");
        await Expect(page.ConnectButton).ToBeVisibleAsync();
        await Expect(page.Tab.Locator("html")).ToHaveAttributeAsync("lang", "en");
    }

    [Fact]
    public async Task Chosen_language_survives_a_reload()
    {
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await page.ChooseLanguageAsync(Words.Vietnamese);
        await page.Tab.ReloadAsync();

        await Expect(page.ConnectButton).ToBeVisibleAsync();
        await Expect(page.Tab.GetByLabel("Khoá truy cập", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.Tab.Locator("html")).ToHaveAttributeAsync("lang", "vi");
    }

    [Fact]
    public async Task Switching_to_Vietnamese_and_back_keeps_every_sample()
    {
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync();
        await page.ConnectAsync(Bed.Server);
        await page.OpenMetricAsync("Memory");
        await page.ExpectMoreSamplesThanAsync(2);

        // Paused, so that no new sample can stand in for a lost one.
        await page.Tab.GetByRole(AriaRole.Button, new() { Name = Words.English.Pause }).ClickAsync();
        await Expect(page.Status(Words.English.Paused)).ToBeVisibleAsync();
        int before = await page.ReadSamplesKeptAsync();

        await page.OpenMenuAsync();
        await page.SwitchLanguageAsync(Words.Vietnamese);
        await Expect(page.Tab.Locator("html")).ToHaveAttributeAsync("lang", "vi");
        await Expect(page.Status(Words.Vietnamese.Paused)).ToBeVisibleAsync();
        int inVietnamese = await page.ReadSamplesKeptAsync();

        await page.OpenMenuAsync();
        await page.SwitchLanguageAsync(Words.English);
        await Expect(page.Tab.Locator("html")).ToHaveAttributeAsync("lang", "en");
        int after = await page.ReadSamplesKeptAsync();

        // One sample may have been on its way when sampling was paused.
        Assert.InRange(inVietnamese, before, before + 1);
        Assert.Equal(inVietnamese, after);
        AssertNone(page.Errors);
    }
}
