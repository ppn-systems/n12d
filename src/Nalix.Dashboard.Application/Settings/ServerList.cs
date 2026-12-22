// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Connection;

namespace Nalix.Dashboard.Application.Settings;

/// <summary>
/// The saved servers, in the order they were added, and the one used last.
/// </summary>
public sealed record ServerList
{
    /// <summary>Gets the servers.</summary>
    public IReadOnlyList<SavedServer> Items { get; init; } = [];

    /// <summary>Gets the identity of the server used last.</summary>
    public string? CurrentId { get; init; }

    /// <summary>Finds a server by its identity.</summary>
    /// <param name="id">The identity.</param>
    /// <returns>The server, or <see langword="null"/>.</returns>
    public SavedServer? Find(string? id) => Items.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.Ordinal));

    /// <summary>Finds a server by its address.</summary>
    /// <param name="endpoint">The address.</param>
    /// <returns>The server, or <see langword="null"/>.</returns>
    public SavedServer? Find(ServerEndpoint endpoint) => Items.FirstOrDefault(s => s.Endpoint.IsSameAddress(endpoint));

    /// <summary>Adds a server, or replaces the one with the same identity.</summary>
    /// <param name="server">The server.</param>
    /// <returns>The new list.</returns>
    public ServerList Put(SavedServer server)
    {
        ArgumentNullException.ThrowIfNull(server);
        return this with { Items = Find(server.Id) is null ? [.. Items, server] : [.. Items.Select(s => s.Id == server.Id ? server : s)] };
    }

    /// <summary>Removes a server.</summary>
    /// <param name="id">The identity.</param>
    /// <returns>The new list.</returns>
    public ServerList Remove(string id) => this with
    {
        Items = [.. Items.Where(s => s.Id != id)],
        CurrentId = CurrentId == id ? null : CurrentId,
    };
}
