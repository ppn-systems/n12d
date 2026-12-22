// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Application.Ports;

/// <summary>
/// Opens and closes the connection to a Nalix server running <c>Nalix.Observability</c>.
/// </summary>
public interface IObservabilityConnection : IAsyncDisposable
{
    /// <summary>Raised when the connection drops unexpectedly; the argument is the reason.</summary>
    event Action<Notice>? Disconnected;

    /// <summary>Gets a value indicating whether the client is connected and authorized.</summary>
    bool IsConnected { get; }

    /// <summary>
    /// Connects, performs the Nalix handshake and presents the access key.
    /// </summary>
    /// <param name="endpoint">The server endpoint.</param>
    /// <param name="accessKey">The access key.</param>
    /// <param name="progress">Receives status transitions while connecting.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task completing once the connection is authorized.</returns>
    Task ConnectAsync(ServerEndpoint endpoint, AccessKey accessKey, Action<ConnectionStatus>? progress, CancellationToken ct);

    /// <summary>Closes the connection.</summary>
    /// <returns>A task completing when closed.</returns>
    Task DisconnectAsync();
}
