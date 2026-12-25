// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Nalix.Dashboard.E2E.Tests.TestSupport;
using Nalix.Dashboard.Pages.Layout;
using static Microsoft.Playwright.Assertions;

namespace Nalix.Dashboard.E2E.Tests;

public sealed class PagesTests(TestBed bed) : BrowserTest(bed)
{
    private const string Absent = "section/token-bucket-limiter";

    [Theory]
    [InlineData(360, "en")]
    [InlineData(360, "vi")]
    [InlineData(1440, "en")]
    [InlineData(1440, "vi")]
    public async Task Every_page_opens_without_an_error_and_fits_the_screen(int width, string language)
    {
        List<string> problems = [];
        DashboardPage page = await NewPageAsync(width: width);
        await page.OpenAsync();
        await page.ChooseLanguageAsync(Words.Of(language));
        await CHECK(page, "connect", problems);

        await page.ConnectAsync(Bed.Server);
        for (int i = 0; i < NavModel.Areas.Count; i++)
        {
            await page.Tab.GetByRole(AriaRole.Navigation, new() { Name = page.Words.Areas, Exact = true }).GetByRole(AriaRole.Link).Nth(i).ClickAsync();
            foreach (NavPage entry in NavModel.Areas[i].Pages)
            {
                if (NavModel.Areas[i].Pages.Count > 1)
                {
                    // The strip of pages comes after the areas, one of which can lead to the same page.
                    await page.Tab.Locator($"nav a[href='{entry.Href}']").Last.ClickAsync();
                }

                await EXPECT_CONTENT(page, entry);
                await CHECK(page, entry.Href, problems);
            }
        }

        await page.OpenSettingsAsync();
        await CHECK(page, NavModel.Settings.Href, problems);

        problems.AddRange(page.Errors);
        problems.AddRange(page.Site.Missing.Select(static path => $"The site has no file {path}"));
        AssertNone(problems);
    }

    [Theory]
    [InlineData("/diagnostics", "Diagnostics")]
    [InlineData("/section/process", "Process")]
    [InlineData("/metric?p=Process.WorkingSetBytes", "Process · Working set")]
    public async Task Address_of_a_page_opens_that_page(string address, string heading)
    {
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync(address);
        await page.ConnectAsync(Bed.Server);

        await Expect(page.Main.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(heading);
        await page.Tab.ReloadAsync();
        await Expect(page.Main.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(heading);
        AssertNone(page.Errors);
    }

    [Fact]
    public async Task Pointing_at_a_type_shows_its_full_name()
    {
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync("/section/instances");
        await page.ConnectAsync(Bed.Server);

        ILocator cell = page.Main.GetByRole(AriaRole.Cell).Filter(new() { HasText = "ISessionService" });
        await cell.HoverAsync();
        ILocator hint = page.Tab.Locator(".ui-hint");
        await Expect(hint).ToContainTextAsync("ISessionService");
        await Expect(hint).ToContainTextAsync("Nalix.Abstractions.Networking.Sessions");

        await page.Tab.Keyboard.PressAsync("Escape");
        await Expect(hint).ToHaveCountAsync(0);
        AssertNone(page.Errors);
    }

    [Fact]
    public async Task Unknown_address_says_so()
    {
        DashboardPage page = await NewPageAsync();
        await page.OpenAsync("/no-such-page");
        await page.ConnectAsync(Bed.Server);

        await Expect(page.Main).ToContainTextAsync("Page not found");
    }

    // The page is open and its data has arrived.
    private static async Task EXPECT_CONTENT(DashboardPage page, NavPage entry)
    {
        await Expect(page.Tab).ToHaveURLAsync($"{page.Site.Url}/{entry.Href}");
        await Expect(page.Main.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeVisibleAsync();
        if (entry.Href == Absent)
        {
            await Expect(page.Main).ToContainTextAsync(page.Words.NotRegistered);
        }
        else if (entry.Href.StartsWith("section/", StringComparison.Ordinal))
        {
            await Expect(page.Main.GetByRole(AriaRole.Term).First).ToBeVisibleAsync();
        }
        else if (entry.Href == "history")
        {
            // A heading and three recorded days, and the chart of a metric picked at first.
            await Expect(page.Main.GetByRole(AriaRole.Row)).ToHaveCountAsync(4);
            await Expect(page.Main.GetByRole(AriaRole.Img, new() { NameRegex = new Regex("^(Process|Tiến trình) · ") }).First).ToBeVisibleAsync();
        }
        else if (entry.Href.Length == 0)
        {
            await Expect(page.Main.GetByText(new Regex("1,284"))).ToBeVisibleAsync();
        }
    }

    private static async Task CHECK(DashboardPage page, string name, List<string> problems)
    {
        problems.AddRange((await page.FindOverflowAsync()).Select(problem => $"{name}: {problem}"));
        if (await page.Tab.Locator("#blazor-error-ui").IsVisibleAsync())
        {
            problems.Add($"{name}: Blazor stopped");
        }
    }
}
