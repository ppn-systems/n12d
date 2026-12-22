// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using Microsoft.Playwright;
using Nalix.Dashboard.E2E.Tests.TestSupport;
using static Microsoft.Playwright.Assertions;

namespace Nalix.Dashboard.E2E.Tests;

public sealed class ExportTests(TestBed bed) : BrowserTest(bed)
{
    [Fact]
    public async Task Export_saves_the_chosen_history()
    {
        DashboardPage page = await OPEN(Bed.Server);
        ILocator dialog = page.Tab.GetByRole(AriaRole.Dialog, new() { Name = "Export history" });
        await dialog.GetByLabel("Period").SelectOptionAsync(new SelectOptionValue { Label = "All 3 days" });
        await dialog.GetByLabel("Detail").SelectOptionAsync(new SelectOptionValue { Label = "Average per 1 h" });
        await dialog.GetByRole(AriaRole.Radio, new() { Name = "one column per metric" }).CheckAsync();

        IDownload download = await page.Tab.RunAndWaitForDownloadAsync(() => dialog.GetByRole(AriaRole.Button, new() { Name = "Export" }).ClickAsync());

        string[] lines = await File.ReadAllLinesAsync(await download.PathAsync(), TestContext.Current.CancellationToken);
        Assert.EndsWith("-1h.csv", download.SuggestedFilename, StringComparison.Ordinal);
        Assert.StartsWith("time,Process.", lines[0], StringComparison.Ordinal);
        Assert.Contains("Process.CpuPercent avg [%],Process.CpuPercent max [%]", lines[0], StringComparison.Ordinal);
        DateTimeOffset[] times = [.. lines.Skip(1).Select(static l => DateTimeOffset.Parse(l.Split(',')[0], CultureInfo.InvariantCulture))];
        Assert.InRange(times.Length, 48, 73);
        Assert.All(times.Zip(times.Skip(1)), static pair => Assert.Equal(TimeSpan.FromHours(1), pair.Second - pair.First));

        await Expect(page.Tab.GetByRole(AriaRole.Dialog, new() { Name = "Export finished" }).GetByRole(AriaRole.Table)).ToContainTextAsync("Process · CPU");
        AssertNone(page.Errors);
    }

    [Theory]
    [InlineData(360)]
    [InlineData(1440)]
    public async Task Dialog_fits_the_screen_and_gives_the_focus_back(int width)
    {
        DashboardPage page = await OPEN(Bed.Server, width);
        ILocator dialog = page.Tab.GetByRole(AriaRole.Dialog);
        await Expect(dialog.GetByRole(AriaRole.Heading, new() { Name = "Export history" })).ToBeFocusedAsync();
        AssertNone(await page.FindOverflowAsync());
        Assert.False(await dialog.EvaluateAsync<bool>("d => [d, ...d.querySelectorAll('.ui-dialog__body')].some(e => e.scrollWidth > e.clientWidth)"));

        await page.Tab.Keyboard.PressAsync("Escape");

        await Expect(dialog).ToHaveCountAsync(0);
        await Expect(EXPORT(page)).ToBeFocusedAsync();
        AssertNone(page.Errors);
    }

    [Fact]
    public async Task Lost_connection_ends_the_export_without_a_file()
    {
        await using FakeServerProcess server = await FakeServerProcess.StartAsync();
        DashboardPage page = await OPEN(server);
        bool saved = false;
        page.Tab.Download += (_, _) => saved = true;
        ILocator dialog = page.Tab.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Period").SelectOptionAsync(new SelectOptionValue { Label = "All 3 days" });

        await dialog.GetByRole(AriaRole.Button, new() { Name = "Export" }).ClickAsync();
        await Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Stop" })).ToBeVisibleAsync();
        await server.KillAsync();

        await Expect(dialog.GetByRole(AriaRole.Alert)).ToContainTextAsync("no file was saved: The connection to the server was lost");
        Assert.False(saved);
    }

    private static ILocator EXPORT(DashboardPage page) => page.Main.GetByRole(AriaRole.Button, new() { Name = "Export", Exact = true });

    private async Task<DashboardPage> OPEN(FakeServerProcess server, int width = 1280)
    {
        DashboardPage page = await NewPageAsync(width: width);
        await page.OpenAsync("/history");
        await page.ConnectAsync(server);
        await EXPORT(page).ClickAsync();
        return page;
    }
}
