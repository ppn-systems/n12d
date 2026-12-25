// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.Playwright;
using Nalix.Dashboard.E2E.Tests.TestSupport;

[assembly: AssemblyFixture(typeof(TestBed))]

namespace Nalix.Dashboard.E2E.Tests.TestSupport;

/// <summary>
/// What all tests share: one browser, one site and one fake server. Each test opens its own browser context.
/// </summary>
/// <remarks>
/// <c>N12D_E2E_CHROMIUM</c> names a Chromium to use instead of the one <c>playwright install</c> downloads.
/// </remarks>
public sealed class TestBed : IAsyncLifetime
{
    // An upper limit for a slow machine, not a wait: every step goes on as soon as its condition holds.
    private const int TimeoutMs = 45_000;

    private IPlaywright? _playwright;

    /// <summary>Gets the browser.</summary>
    internal IBrowser Browser { get; private set; } = default!;

    /// <summary>Gets the published site.</summary>
    internal SiteServer Site { get; private set; } = default!;

    /// <summary>Gets the server the dashboard connects to.</summary>
    internal FakeServerProcess Server { get; private set; } = default!;

    /// <summary>Gets the limit of one step, in milliseconds.</summary>
    internal static int StepTimeoutMs => TimeoutMs;

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        Site = await SiteServer.StartAsync();
        // One component is left out, for the page of a section the server does not have.
        Server = await FakeServerProcess.StartAsync(without: ["TokenBucketLimiter"]);

        Assertions.SetDefaultExpectTimeout(TimeoutMs);
        _playwright = await Playwright.CreateAsync();
        string? path = System.Environment.GetEnvironmentVariable("N12D_E2E_CHROMIUM");

        // The full Chromium, also without a window: the small headless shell cannot install apps.
        Browser = await _playwright.Chromium.LaunchAsync(string.IsNullOrEmpty(path) ? new() { Channel = "chromium" } : new() { ExecutablePath = path });
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Browser is not null)
        {
            await Browser.DisposeAsync();
        }

        _playwright?.Dispose();
        if (Server is not null)
        {
            await Server.DisposeAsync();
        }

        if (Site is not null)
        {
            await Site.DisposeAsync();
        }
    }
}
