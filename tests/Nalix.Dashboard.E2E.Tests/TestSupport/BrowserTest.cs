// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.Playwright;

namespace Nalix.Dashboard.E2E.Tests.TestSupport;

/// <summary>
/// Base of the browser tests: gives each test a browser context of its own and keeps a screenshot when it fails.
/// </summary>
/// <remarks>Set <c>N12D_E2E_TRACE=1</c> to also keep a Playwright trace, which slows the tests down.</remarks>
/// <param name="bed">The shared browser and servers.</param>
public abstract class BrowserTest(TestBed bed) : IAsyncLifetime
{
    private static readonly bool s_trace = System.Environment.GetEnvironmentVariable("N12D_E2E_TRACE") is "1" or "true";

    private readonly List<DashboardPage> _pages = [];

    /// <summary>Gets the shared browser and servers.</summary>
    protected TestBed Bed { get; } = bed;

    /// <inheritdoc/>
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        bool failed = TestContext.Current.TestState?.Result == TestResult.Failed;
        for (int i = 0; i < _pages.Count; i++)
        {
            IBrowserContext context = _pages[i].Tab.Context;
            if (failed)
            {
                await KEEP(_pages[i], $"{FILE_NAME(TestContext.Current.Test!.TestDisplayName)}-{i + 1}");
            }

            await context.DisposeAsync();
        }
    }

    /// <summary>Opens a tab in a new browser context, without cookies, storage or cache.</summary>
    /// <param name="site">The site; the shared one when omitted.</param>
    /// <param name="width">The width of the window.</param>
    /// <returns>The tab, still blank.</returns>
    private protected async Task<DashboardPage> NewPageAsync(SiteServer? site = null, int width = 1440)
    {
        IBrowserContext context = await Bed.Browser.NewContextAsync(new()
        {
            ViewportSize = new() { Width = width, Height = 900 },
            ReducedMotion = ReducedMotion.Reduce,
        });
        context.SetDefaultTimeout(TestBed.StepTimeoutMs);
        if (s_trace)
        {
            await context.Tracing.StartAsync(new() { Screenshots = true, Snapshots = true });
        }

        DashboardPage page = new(await context.NewPageAsync(), site ?? Bed.Site);
        _pages.Add(page);
        return page;
    }

    /// <summary>Fails with all problems, in full.</summary>
    /// <param name="problems">What was found.</param>
    protected static void AssertNone(IReadOnlyCollection<string> problems)
    {
        ArgumentNullException.ThrowIfNull(problems);
        if (problems.Count > 0)
        {
            Assert.Fail(string.Join('\n', problems));
        }
    }

    private static async Task KEEP(DashboardPage page, string name)
    {
        string path = Path.Combine(Paths.Failures, name);
        _ = Directory.CreateDirectory(Paths.Failures);
        await File.WriteAllLinesAsync(path + ".txt", [page.Tab.Url, .. page.Errors]);
        if (s_trace)
        {
            await page.Tab.Context.Tracing.StopAsync(new() { Path = path + ".zip" });
        }

        try
        {
            _ = await page.Tab.ScreenshotAsync(new() { Path = path + ".png" });
        }
        catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
        {
            // A crashed tab has no picture; the test's own failure is what matters.
        }
    }

    // "Nalix.Dashboard.E2E.Tests.PagesTests.Every_page(width: 360)" becomes "PagesTests-Every_page-width-360".
    private static string FILE_NAME(string test)
    {
        string name = test.Replace(typeof(BrowserTest).Assembly.GetName().Name + ".", string.Empty, StringComparison.Ordinal);
        return string.Join('-', name.Split([.. name.Where(static c => !char.IsAsciiLetterOrDigit(c) && c != '_')], StringSplitOptions.RemoveEmptyEntries));
    }
}
