// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Settings;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Infrastructure.Browser;
using Nalix.Dashboard.Infrastructure.Tests.TestSupport;

namespace Nalix.Dashboard.Infrastructure.Tests.Browser;

/// <summary>
/// Tests for BrowserSettingsStore: where keys go, and carrying over the single server of earlier versions.
/// </summary>
public sealed class BrowserSettingsStoreTests
{
    private const string OldSettings = """{"endpoint":{"host":"game.example","port":8443,"path":"/live/","useTls":true,"timeoutMs":5000},"intervalMs":2000,"historySize":600,"rememberKey":true,"theme":"dark","language":"vi"}""";

    private static readonly string s_key = new('c', AccessKey.HexLength);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Load_CarriesTheOldServerAndKeyOver(bool remembered)
    {
        FakeBrowser browser = new() { Local = { ["n12d.settings"] = OldSettings } };
        Dictionary<string, string> area = remembered ? browser.Local : browser.Session;
        area["n12d.key"] = s_key;
        BrowserSettingsStore store = new(browser);

        DashboardSettings settings = await store.LoadAsync();
        ServerList servers = await store.LoadServersAsync();

        Assert.Equal("dark vi 2000", $"{settings.Theme} {settings.Language} {settings.IntervalMs}");
        SavedServer server = Assert.Single(servers.Items);
        Assert.Equal("wss://game.example:8443/live/", server.Endpoint.ToString());
        Assert.True(server.RememberKey, "still remembers");
        Assert.Equal(server.Id, servers.CurrentId);
        Assert.Equal(s_key, await store.LoadKeyAsync(server.Id));
        Assert.Equal(s_key, area["n12d.key." + server.Id]);
        Assert.False(area.ContainsKey("n12d.key"), "the old entry is gone");
        Assert.Equal(server.Id, Assert.Single((await store.LoadServersAsync()).Items).Id);
    }

    [Fact]
    public async Task Load_ASecondOldTab_BringsItsKeyToTheSameServer()
    {
        FakeBrowser first = new() { Local = { ["n12d.settings"] = OldSettings } };
        first.Session["n12d.key"] = s_key;
        _ = await new BrowserSettingsStore(first).LoadServersAsync();

        FakeBrowser second = new() { Local = first.Local };
        second.Session["n12d.key"] = s_key;
        BrowserSettingsStore store = new(second);
        SavedServer server = Assert.Single((await store.LoadServersAsync()).Items);
        Assert.Equal(s_key, await store.LoadKeyAsync(server.Id));
    }

    [Fact]
    public async Task Load_WithoutAKey_KeepsTheOldAddressButNotTheDefaultOne()
    {
        BrowserSettingsStore used = new(new FakeBrowser { Local = { ["n12d.settings"] = OldSettings } });
        Assert.Equal("game.example", Assert.Single((await used.LoadServersAsync()).Items).Label);

        BrowserSettingsStore untouched = new(new FakeBrowser { Local = { ["n12d.settings"] = """{"endpoint":{"host":"localhost","port":443,"path":"/ws/","useTls":true,"timeoutMs":5000},"theme":"dark"}""" } });
        Assert.Empty((await untouched.LoadServersAsync()).Items);
    }

    [Fact]
    public async Task Load_AfterRemovingTheOldServer_DoesNotBringItBack()
    {
        BrowserSettingsStore store = new(new FakeBrowser { Local = { ["n12d.settings"] = OldSettings } });
        ServerList servers = await store.LoadServersAsync();
        await store.SaveServersAsync(servers.Remove(servers.Items[0].Id));
        Assert.Empty((await store.LoadServersAsync()).Items);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"items":null}""")]
    [InlineData("""{"items":[null,{"id":""},{"id":"1","endpoint":null}]}""")]
    public async Task Load_DropsWhatIsNotAServer(string json)
        => Assert.Empty((await new BrowserSettingsStore(new FakeBrowser { Local = { ["n12d.servers"] = json } }).LoadServersAsync()).Items);

    [Fact]
    public async Task Keys_AreSeparateAndNeverPartOfTheJson()
    {
        FakeBrowser browser = new();
        BrowserSettingsStore store = new(browser);
        SavedServer a = SavedServer.Create(new ServerEndpoint { Host = "a.example" }, "A");
        SavedServer b = SavedServer.Create(new ServerEndpoint { Host = "b.example" }) with { RememberKey = true };
        await store.SaveServersAsync(new ServerList { Items = [a, b], CurrentId = b.Id });
        await store.SaveKeyAsync(a.Id, s_key, remember: false);
        await store.SaveKeyAsync(b.Id, s_key, remember: true);

        Assert.Equal("n12d.key." + a.Id, Assert.Single(browser.Session, p => p.Value == s_key).Key);
        Assert.Equal("n12d.key." + b.Id, Assert.Single(browser.Local, p => p.Value == s_key).Key);
        Assert.DoesNotContain(s_key, browser.Local["n12d.servers"], StringComparison.Ordinal);

        await store.SaveKeyAsync(a.Id, null, remember: false);
        Assert.Null(await store.LoadKeyAsync(a.Id));
        Assert.Equal(s_key, await store.LoadKeyAsync(b.Id));
        Assert.Equal([a, b], (await store.LoadServersAsync()).Items);
    }

    [Fact]
    public async Task EachTab_ReturnsToItsOwnServer()
    {
        FakeBrowser first = new();
        FakeBrowser second = new() { Local = first.Local };
        SavedServer a = SavedServer.Create(new ServerEndpoint { Host = "a.example" });
        SavedServer b = SavedServer.Create(new ServerEndpoint { Host = "b.example" });
        ServerList servers = new() { Items = [a, b] };
        await new BrowserSettingsStore(first).SaveServersAsync(servers with { CurrentId = a.Id });
        await new BrowserSettingsStore(second).SaveServersAsync(servers with { CurrentId = b.Id });

        Assert.Equal(a.Id, (await new BrowserSettingsStore(first).LoadServersAsync()).CurrentId);
        Assert.Equal(b.Id, (await new BrowserSettingsStore(new FakeBrowser { Local = first.Local }).LoadServersAsync()).CurrentId);
    }
}
