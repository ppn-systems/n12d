// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Settings;
using Nalix.Dashboard.Domain.Connection;

namespace Nalix.Dashboard.Application.Connection;

/// <summary>
/// What is typed on the connect screen, and the server it describes.
/// </summary>
public sealed class ServerForm
{
    private const int SecurePort = 443;
    private const int PlainPort = 80;
    private const string DefaultPath = "/ws/";

    private bool _useTls = true;
    private bool _wasSubmitted;

    /// <summary>Gets or sets what to call a new server; blank for its host.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the host.</summary>
    public string Host { get; set; } = "localhost";

    /// <summary>Gets or sets the port.</summary>
    public int Port { get; set; } = SecurePort;

    /// <summary>Gets or sets the WebSocket path.</summary>
    public string Path { get; set; } = DefaultPath;

    /// <summary>
    /// Gets or sets a value indicating whether to use <c>wss://</c>. Changing it moves the port between the standard 443 and 80
    /// when it is still on the other standard one.
    /// </summary>
    public bool UseTls
    {
        get => _useTls;
        set
        {
            _useTls = value;
            Port = (value, Port) switch
            {
                (true, PlainPort) => SecurePort,
                (false, SecurePort) => PlainPort,
                _ => Port,
            };
        }
    }

    /// <summary>Gets or sets the access key.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether to keep the key across browser restarts.</summary>
    public bool RememberKey { get; set; }

    /// <summary>Gets a value indicating whether no key is typed.</summary>
    public bool IsKeyBlank => string.IsNullOrWhiteSpace(Key);

    /// <summary>Gets a value indicating whether the typed key has the right form.</summary>
    public bool IsKeyValid => AccessKey.TryParse(Key, out _);

    /// <summary>Gets a value indicating whether to point out the key. Nobody is corrected while still typing.</summary>
    public bool IsKeyRefused => _wasSubmitted && !IsKeyValid;

    /// <summary>Gets the address; blank fields stand for the usual ones.</summary>
    public ServerEndpoint Endpoint => new()
    {
        Host = string.IsNullOrWhiteSpace(Host) ? "localhost" : Host.Trim(),
        Port = (ushort)Math.Clamp(Port, 1, ushort.MaxValue),
        Path = string.IsNullOrWhiteSpace(Path) ? "/" : Path.Trim(),
        UseTls = UseTls,
    };

    /// <summary>Notes that the form was sent.</summary>
    public void Submit() => _wasSubmitted = true;

    /// <summary>Starts over for a server that is not saved yet.</summary>
    public void Clear()
    {
        CLEAR_KEY();
        _useTls = true;
        (Name, Host, Port, Path, RememberKey) = (string.Empty, string.Empty, SecurePort, DefaultPath, false);
    }

    /// <summary>Takes over a saved server. Its key is never shown.</summary>
    /// <param name="server">The server.</param>
    public void Fill(SavedServer server)
    {
        ArgumentNullException.ThrowIfNull(server);
        CLEAR_KEY();
        _useTls = server.Endpoint.UseTls;
        (Host, Port, Path, RememberKey) = (server.Endpoint.Host, server.Endpoint.Port, server.Endpoint.Path, server.RememberKey);
    }

    private void CLEAR_KEY()
    {
        Key = string.Empty;
        _wasSubmitted = false;
    }
}
