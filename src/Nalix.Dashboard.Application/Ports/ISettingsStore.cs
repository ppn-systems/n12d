// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Settings;

namespace Nalix.Dashboard.Application.Ports;

/// <summary>
/// Persists preferences, the saved servers and their access keys in the browser.
/// </summary>
public interface ISettingsStore
{
    /// <summary>Loads settings, returning defaults when none are stored.</summary>
    /// <returns>The settings.</returns>
    ValueTask<DashboardSettings> LoadAsync();

    /// <summary>Saves settings.</summary>
    /// <param name="settings">The settings.</param>
    /// <returns>A task completing when saved.</returns>
    ValueTask SaveAsync(DashboardSettings settings);

    /// <summary>Loads the saved servers, with the one this tab used last as the current one.</summary>
    /// <returns>The servers; empty when none are stored.</returns>
    ValueTask<ServerList> LoadServersAsync();

    /// <summary>Saves the servers. Access keys are not part of them.</summary>
    /// <param name="servers">The servers.</param>
    /// <returns>A task completing when saved.</returns>
    ValueTask SaveServersAsync(ServerList servers);

    /// <summary>Loads the access key of one server from session or local storage.</summary>
    /// <param name="serverId">The identity of the server.</param>
    /// <returns>The key, or <see langword="null"/>.</returns>
    ValueTask<string?> LoadKeyAsync(string serverId);

    /// <summary>
    /// Saves the access key of one server: to local storage when <paramref name="remember"/> is set, otherwise to
    /// session storage only. Passing <see langword="null"/> clears both. Keys of other servers are not touched.
    /// </summary>
    /// <param name="serverId">The identity of the server.</param>
    /// <param name="key">The key, or <see langword="null"/> to clear.</param>
    /// <param name="remember">Whether to persist across browser restarts.</param>
    /// <returns>A task completing when saved.</returns>
    ValueTask SaveKeyAsync(string serverId, string? key, bool remember);
}
