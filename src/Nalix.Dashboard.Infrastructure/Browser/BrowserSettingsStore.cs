// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.JSInterop;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Application.Settings;
using Nalix.Dashboard.Domain.Connection;

namespace Nalix.Dashboard.Infrastructure.Browser;

/// <summary>
/// <see cref="ISettingsStore"/> over the browser's local and session storage (<c>wwwroot/js/n12d.js</c>).
/// </summary>
/// <remarks>
/// Every server has its own access key entry. It goes to session storage by default, so closing the browser forgets
/// it; it is written to local storage only when the user opts in. The server list never contains a key.
/// </remarks>
public sealed class BrowserSettingsStore(IJSRuntime js) : ISettingsStore
{
    private const string Local = "local";
    private const string Session = "session";
    private const string SettingsKey = "n12d.settings";
    private const string ServersKey = "n12d.servers";
    private const string CurrentServerKey = "n12d.server";
    private const string LegacyAccessKey = "n12d.key";

    /// <inheritdoc/>
    public async ValueTask<DashboardSettings> LoadAsync()
        => PARSE(await GET(Local, SettingsKey), SettingsJsonContext.Default.DashboardSettings) ?? new DashboardSettings();

    /// <inheritdoc/>
    public ValueTask SaveAsync(DashboardSettings settings)
        => SET(Local, SettingsKey, JsonSerializer.Serialize(settings, SettingsJsonContext.Default.DashboardSettings));

    /// <inheritdoc/>
    public async ValueTask<ServerList> LoadServersAsync()
    {
        string? json = await GET(Local, ServersKey);
        ServerList servers = PARSE(json, SettingsJsonContext.Default.ServerList) ?? new ServerList();

        // Whatever the storage holds, an entry that cannot be opened or told apart is not a server.
        servers = servers with
        {
            Items = [.. (servers.Items ?? []).Where(static s => s is { Endpoint.Host.Length: > 0, Id.Length: > 0 }).DistinctBy(static s => s.Id)],
        };

        servers = await MIGRATE(servers, isNew: json is null);

        // Each tab returns to its own server; a new tab starts with the one used last anywhere.
        return servers with { CurrentId = await GET(Session, CurrentServerKey) ?? servers.CurrentId };
    }

    /// <inheritdoc/>
    public async ValueTask SaveServersAsync(ServerList servers)
    {
        ArgumentNullException.ThrowIfNull(servers);
        await SET(Local, ServersKey, JsonSerializer.Serialize(servers, SettingsJsonContext.Default.ServerList));
        await (servers.CurrentId is { } id ? SET(Session, CurrentServerKey, id) : REMOVE(Session, CurrentServerKey));
    }

    /// <inheritdoc/>
    public async ValueTask<string?> LoadKeyAsync(string serverId)
        => await GET(Session, KEY_OF(serverId)) ?? await GET(Local, KEY_OF(serverId));

    /// <inheritdoc/>
    public async ValueTask SaveKeyAsync(string serverId, string? key, bool remember)
    {
        await REMOVE(Local, KEY_OF(serverId));
        await REMOVE(Session, KEY_OF(serverId));
        if (key is not null)
        {
            await SET(remember ? Local : Session, KEY_OF(serverId), key);
        }
    }

    private static string KEY_OF(string serverId) => LegacyAccessKey + "." + serverId;

    private static T? PARSE<T>(string? json, JsonTypeInfo<T> type)
        where T : class
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(json, type);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Earlier versions knew one server: its endpoint in the settings and its key under "n12d.key". A key in session storage
    // belongs to one tab, so a tab may still bring its key after another one has carried the server over.
    private async ValueTask<ServerList> MIGRATE(ServerList servers, bool isNew)
    {
        string? sessionKey = await GET(Session, LegacyAccessKey);
        string? key = sessionKey ?? await GET(Local, LegacyAccessKey);
        if (!isNew && key is null)
        {
            return servers;
        }

        LegacyServer? legacy = PARSE(await GET(Local, SettingsKey), SettingsJsonContext.Default.LegacyServer);
        if (legacy?.Endpoint is { Host.Length: > 0 } endpoint && (key is not null || endpoint != new ServerEndpoint()))
        {
            SavedServer server = servers.Find(endpoint) ?? SavedServer.Create(endpoint) with { RememberKey = legacy.RememberKey };
            servers = servers.Put(server) with { CurrentId = server.Id };
            await SaveServersAsync(servers);
            if (key is not null)
            {
                await SaveKeyAsync(server.Id, key, remember: sessionKey is null);
            }
        }

        await REMOVE(Session, LegacyAccessKey);
        await REMOVE(Local, LegacyAccessKey);
        return servers;
    }

    private ValueTask<string?> GET(string area, string key) => js.InvokeAsync<string?>("n12d.storage.get", area, key);

    private ValueTask SET(string area, string key, string value) => js.InvokeVoidAsync("n12d.storage.set", area, key, value);

    private ValueTask REMOVE(string area, string key) => js.InvokeVoidAsync("n12d.storage.remove", area, key);
}
