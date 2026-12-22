// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Connection;

/// <summary>
/// Where and how to reach a Nalix server's WebSocket listener.
/// </summary>
public sealed record ServerEndpoint
{
    /// <summary>Gets the host name or address.</summary>
    public string Host { get; init; } = "localhost";

    /// <summary>Gets the TCP port.</summary>
    public ushort Port { get; init; } = 443;

    /// <summary>Gets the WebSocket path.</summary>
    public string Path { get; init; } = "/ws/";

    /// <summary>Gets a value indicating whether to use <c>wss://</c>.</summary>
    public bool UseTls { get; init; } = true;

    /// <summary>Gets the connect and request timeout in milliseconds.</summary>
    public int TimeoutMs { get; init; } = 5000;

    /// <summary>Compares where two endpoints lead, whatever their timeout.</summary>
    /// <param name="other">The other endpoint.</param>
    /// <returns><see langword="true"/> when both reach the same listener.</returns>
    public bool IsSameAddress(ServerEndpoint? other) => other is not null
        && string.Equals(Host, other.Host, StringComparison.OrdinalIgnoreCase)
        && Port == other.Port
        && string.Equals(Path, other.Path, StringComparison.Ordinal)
        && UseTls == other.UseTls;

    /// <inheritdoc/>
    public override string ToString() => $"{(UseTls ? "wss" : "ws")}://{Host}:{Port}{Path}";
}
