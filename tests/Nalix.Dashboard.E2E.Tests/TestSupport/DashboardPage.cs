// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Nalix.Dashboard.E2E.Tests.TestSupport;

/// <summary>
/// The dashboard in a browser tab, in the terms of its user.
/// </summary>
/// <remarks>
/// Elements are found by role, label or id, never by layout. What changes on the connect screen or in the header changes
/// here, once.
/// </remarks>
internal sealed class DashboardPage
{
    private readonly ConcurrentQueue<string> _errors = new();
    private int _sockets;

    /// <summary>Initializes a new instance of the <see cref="DashboardPage"/> class.</summary>
    /// <param name="tab">The browser tab.</param>
    /// <param name="site">The site it opens.</param>
    public DashboardPage(IPage tab, SiteServer site)
    {
        Tab = tab;
        Site = site;
        tab.WebSocket += (_, _) => Interlocked.Increment(ref _sockets);
        tab.PageError += (_, error) => _errors.Enqueue($"{tab.Url}: {error}");
        tab.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                _errors.Enqueue($"{tab.Url}: {message.Text}");
            }
        };
    }

    /// <summary>Gets the browser tab.</summary>
    public IPage Tab { get; }

    /// <summary>Gets the site.</summary>
    public SiteServer Site { get; }

    /// <summary>Gets or sets the words on screen.</summary>
    public Words Words { get; set; } = Words.English;

    /// <summary>Gets the console errors and unhandled exceptions so far.</summary>
    public IReadOnlyCollection<string> Errors => _errors;

    /// <summary>Gets the number of WebSockets opened so far.</summary>
    public int Sockets => Volatile.Read(ref _sockets);

    /// <summary>Gets the button that submits the connect form.</summary>
    public ILocator ConnectButton => Tab.GetByRole(AriaRole.Button, new() { Name = Words.Connect, Exact = true });

    /// <summary>Gets the access key field.</summary>
    public ILocator KeyField => Tab.Locator("#key");

    /// <summary>Gets the content of the current page.</summary>
    public ILocator Main => Tab.GetByRole(AriaRole.Main);

    /// <summary>Gets the message about a new version.</summary>
    public ILocator UpdateNotice => Tab.GetByRole(AriaRole.Status).Filter(new() { HasText = "A new version is ready" });

    /// <summary>Opens an address of the site.</summary>
    /// <param name="path">The path.</param>
    /// <returns>A task completing when the page is loaded.</returns>
    public Task OpenAsync(string path = "/") => Tab.GotoAsync(Site.Url + path);

    /// <summary>Gets the connection status in the header.</summary>
    /// <param name="status">The word shown.</param>
    /// <returns>The element.</returns>
    public ILocator Status(string status) =>
        Tab.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Status).Filter(new() { HasTextRegex = new Regex("^" + Regex.Escape(status) + "(,|$)") });

    /// <summary>Fills in the connect form and submits it.</summary>
    /// <param name="port">The port on this machine.</param>
    /// <param name="key">The access key.</param>
    /// <returns>A task completing when the form is submitted.</returns>
    public async Task SubmitAsync(int port, string key)
    {
        await Tab.Locator("#host").FillAsync("127.0.0.1");
        ILocator secure = Tab.GetByRole(AriaRole.Switch, new() { Name = "wss://" });
        if (await secure.GetAttributeAsync("aria-checked") == "true")
        {
            await secure.ClickAsync();
            await Expect(secure).ToHaveAttributeAsync("aria-checked", "false");
        }

        // After the switch, which may change the port.
        await Tab.Locator("#port").FillAsync(port.ToString(CultureInfo.InvariantCulture));
        await Tab.Locator("#path").FillAsync("/ws/");
        await KeyField.FillAsync(key);
        await ConnectButton.ClickAsync();
    }

    /// <summary>Connects and waits for live data.</summary>
    /// <param name="server">The server.</param>
    /// <returns>A task completing when connected.</returns>
    public async Task ConnectAsync(FakeServerProcess server)
    {
        await SubmitAsync(server.Port, server.Key);
        await ExpectLiveAsync();
    }

    /// <summary>Waits until samples arrive.</summary>
    /// <returns>A task completing when the header says so.</returns>
    public async Task ExpectLiveAsync()
    {
        // The round trip follows the word once there is a sample.
        await Expect(Status(Words.Live)).ToContainTextAsync("ms");
    }

    /// <summary>Chooses a language on the connect screen.</summary>
    /// <param name="words">The words of the language.</param>
    /// <returns>A task completing when the screen shows it.</returns>
    public async Task ChooseLanguageAsync(Words words)
    {
        await Tab.GetByRole(AriaRole.Button, new() { Name = words.Name, Exact = true }).ClickAsync();
        Words = words;
        await Expect(ConnectButton).ToBeVisibleAsync();
    }

    /// <summary>Switches to a language in the header's menu.</summary>
    /// <param name="words">The words of the language.</param>
    /// <returns>A task completing when the shell shows it.</returns>
    public async Task SwitchLanguageAsync(Words words)
    {
        await MENU_ITEM(words.Name).ClickAsync();
        Words = words;
        await Expect(Tab.GetByRole(AriaRole.Navigation, new() { Name = words.Areas, Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>Opens the header's menu.</summary>
    /// <returns>A task completing when it is open.</returns>
    public async Task OpenMenuAsync()
    {
        ILocator more = Tab.GetByRole(AriaRole.Button, new() { Name = Words.More, Exact = true });
        await more.ClickAsync();
        await Expect(Tab.GetByRole(AriaRole.Menu)).ToBeVisibleAsync();
    }

    /// <summary>Opens the form that adds a server, from the header's menu while only one is saved.</summary>
    /// <returns>A task completing when the form is open.</returns>
    public async Task AddServerAsync()
    {
        await OpenMenuAsync();
        await MENU_ITEM("Add server").ClickAsync();
        await Expect(Tab.Locator("#name")).ToBeVisibleAsync();
    }

    /// <summary>Switches to a saved server in the header's menu.</summary>
    /// <param name="server">The server.</param>
    /// <returns>A task completing when its samples arrive.</returns>
    public async Task SwitchServerAsync(FakeServerProcess server)
    {
        await OpenMenuAsync();
        await Tab.GetByRole(AriaRole.Menuitemradio).Filter(new() { HasText = $":{server.Port}/" }).ClickAsync();
        await Expect(Tab.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);
        await ExpectLiveAsync();
    }

    /// <summary>Opens the settings through the header's menu.</summary>
    /// <returns>A task completing when the page is open.</returns>
    public async Task OpenSettingsAsync()
    {
        await OpenMenuAsync();
        await MENU_ITEM(Words.Settings).ClickAsync();
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Level = 1, Name = Words.Settings })).ToBeVisibleAsync();
    }

    /// <summary>Opens the page of one metric by clicking its lane on the overview.</summary>
    /// <param name="lane">The label of the lane.</param>
    /// <returns>A task completing when the page is open.</returns>
    public async Task OpenMetricAsync(string lane)
    {
        await Lane(lane).ClickAsync();
        await Expect(Main.GetByText(new Regex(Words.SamplesKept))).ToBeVisibleAsync();
    }

    /// <summary>Gets a measurement of the overview.</summary>
    /// <param name="label">Its label.</param>
    /// <returns>The link with the label and the current values.</returns>
    public ILocator Lane(string label) => Main.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^" + Regex.Escape(label) + @"\b") });

    /// <summary>Reads how many samples the metric page says are kept.</summary>
    /// <returns>The number.</returns>
    public async Task<int> ReadSamplesKeptAsync()
    {
        string text = await Main.GetByText(new Regex(Words.SamplesKept)).InnerTextAsync();
        return int.Parse(Regex.Match(text, Words.SamplesKept).Groups[1].Value, CultureInfo.InvariantCulture);
    }

    /// <summary>Waits until the metric page says that more samples are kept.</summary>
    /// <param name="count">The number to exceed.</param>
    /// <returns>A task completing when it does.</returns>
    public Task ExpectMoreSamplesThanAsync(int count) => Tab.WaitForFunctionAsync(
        "([pattern, count]) => Number(document.querySelector('main')?.innerText.match(new RegExp(pattern))?.[1] ?? 0) > count",
        new object[] { Words.SamplesKept, count });

    /// <summary>Waits until the worker has stored the site and answers for it.</summary>
    /// <returns>A task completing when it controls the page.</returns>
    public Task ExpectKeptOnDeviceAsync() => Tab.WaitForFunctionAsync("() => navigator.serviceWorker.controller?.state === 'activated'");

    /// <summary>
    /// Finds content that is wider than its place. The document and the page's scroller must not scroll sideways, and
    /// neither may the header; a table may, inside a box of its own.
    /// </summary>
    /// <returns>What is too wide, or an empty array.</returns>
    public async Task<string[]> FindOverflowAsync() => await Tab.EvaluateAsync<string[]>(
        """
        async () => {
          await document.fonts.ready;
          const found = [];
          for (const box of [document.documentElement, ...document.querySelectorAll("main, header")]) {
            if (box.scrollWidth <= box.clientWidth) continue;
            const edge = box.getBoundingClientRect().left + box.clientWidth;
            const wide = [...box.querySelectorAll("*")].filter(e => e.getBoundingClientRect().right > edge + 1)
              .slice(0, 5).map(e => `${e.tagName.toLowerCase()}.${e.className}`);
            found.push(`${box.tagName.toLowerCase()} is ${box.scrollWidth - box.clientWidth}px too wide: ${wide.join(", ")}`);
          }
          return found;
        }
        """);

    private ILocator MENU_ITEM(string name) => Tab.GetByRole(AriaRole.Menuitem, new() { Name = name, Exact = true });
}
