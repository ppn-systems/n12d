// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Application.Settings;
using Nalix.Dashboard.Domain.Connection;

namespace Nalix.Dashboard.Application.Connection;

/// <summary>
/// The saved servers and which of them can be opened without asking for a key.
/// </summary>
/// <param name="store">Where they are stored.</param>
internal sealed class ServerDirectory(ISettingsStore store)
{
    private ServerList _servers = new();
    private HashSet<string> _knownKeys = new(StringComparer.Ordinal);

    /// <summary>Gets the saved servers.</summary>
    public IReadOnlyList<SavedServer> Items => _servers.Items;

    /// <summary>Gets the server this tab used last.</summary>
    public SavedServer? Current => _servers.Find(_servers.CurrentId);

    /// <summary>Finds a server by identity.</summary>
    /// <param name="serverId">The identity.</param>
    /// <returns>The server, or <see langword="null"/>.</returns>
    public SavedServer? Find(string? serverId) => _servers.Find(serverId);

    /// <summary>Finds a server by address.</summary>
    /// <param name="endpoint">The address.</param>
    /// <returns>The server, or <see langword="null"/>.</returns>
    public SavedServer? Find(ServerEndpoint endpoint) => _servers.Find(endpoint);

    /// <summary>Tells whether the key of a server is stored.</summary>
    /// <param name="serverId">The identity of the server.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    public bool HasKey(string serverId) => _knownKeys.Contains(serverId);

    /// <summary>Reads the servers and their keys anew.</summary>
    /// <returns>A task completing when read.</returns>
    public async Task ReadAsync()
    {
        ServerList servers = await store.LoadServersAsync();
        HashSet<string> known = new(StringComparer.Ordinal);
        foreach (SavedServer server in servers.Items)
        {
            if (AccessKey.TryParse(await store.LoadKeyAsync(server.Id), out _))
            {
                _ = known.Add(server.Id);
            }
        }

        _servers = servers;
        _knownKeys = known;
    }

    /// <summary>Changes the saved servers.</summary>
    /// <param name="edit">Makes the new list out of the stored one.</param>
    /// <returns>A task completing when saved.</returns>
    public async Task EditAsync(Func<ServerList, ServerList> edit)
    {
        // Another tab may have changed the list since it was read, so every edit starts from what is stored.
        await store.SaveServersAsync(edit(await store.LoadServersAsync()));
        await ReadAsync();
    }

    /// <summary>Loads the key of a server.</summary>
    /// <param name="serverId">The identity of the server.</param>
    /// <returns>The key, or <see langword="null"/> when it has to be typed.</returns>
    public async Task<AccessKey?> LoadKeyAsync(string serverId)
    {
        if (!AccessKey.TryParse(await store.LoadKeyAsync(serverId), out AccessKey? key))
        {
            _ = _knownKeys.Remove(serverId);
        }

        return key;
    }

    /// <summary>Stores the key of a server.</summary>
    /// <param name="server">The server, which tells whether its key outlives the browser session.</param>
    /// <param name="key">The key.</param>
    /// <returns>A task completing when stored.</returns>
    public async Task SaveKeyAsync(SavedServer server, AccessKey key)
    {
        // Known at once: the user may switch away before the browser has stored it.
        _ = _knownKeys.Add(server.Id);
        await store.SaveKeyAsync(server.Id, key.Hex, server.RememberKey);
    }

    /// <summary>Forgets the key of a server.</summary>
    /// <param name="serverId">The identity of the server.</param>
    /// <returns>A task completing when removed from the browser.</returns>
    public async Task ForgetKeyAsync(string serverId)
    {
        _ = _knownKeys.Remove(serverId);
        await store.SaveKeyAsync(serverId, null, remember: false);
    }
}
