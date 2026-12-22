// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Connection;

namespace Nalix.Dashboard.Application.Settings;

/// <summary>
/// A server the user has connected to. Its access key is stored apart from it (<see cref="Ports.ISettingsStore"/>).
/// </summary>
public sealed record SavedServer
{
    /// <summary>The most characters kept of a name.</summary>
    public const int MaxNameLength = 40;

    /// <summary>Gets the identity, which stays the same when the server is renamed.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Gets the name the user chose; empty to show the host.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets where to reach the server.</summary>
    public ServerEndpoint Endpoint { get; init; } = new();

    /// <summary>Gets a value indicating whether the access key is kept in local storage across browser restarts.</summary>
    public bool RememberKey { get; init; }

    /// <summary>Gets what to call the server on screen.</summary>
    public string Label => string.IsNullOrEmpty(Name) ? Endpoint.Host : Name;

    /// <summary>Creates a server with a new identity.</summary>
    /// <param name="endpoint">Where to reach the server.</param>
    /// <param name="name">The name as typed.</param>
    /// <returns>The server.</returns>
    public static SavedServer Create(ServerEndpoint endpoint, string? name = null)
        => new SavedServer { Id = Guid.NewGuid().ToString("N"), Endpoint = endpoint }.WithName(name);

    /// <summary>Renames the server.</summary>
    /// <param name="name">The name as typed; blank to show the host again.</param>
    /// <returns>The renamed server.</returns>
    public SavedServer WithName(string? name)
    {
        string trimmed = name?.Trim() ?? string.Empty;
        return this with { Name = trimmed.Length > MaxNameLength ? trimmed[..MaxNameLength].TrimEnd() : trimmed };
    }
}
