// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Logging;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Application.Connection;

/// <summary>
/// Owns the connection lifecycle: connecting, noticing a lost connection and reopening it.
/// </summary>
/// <remarks>
/// At most one attempt runs at a time. Starting another one, or disconnecting, cancels it, so a late
/// success can never bring back a connection the user has already left.
/// </remarks>
public sealed class ConnectionSupervisor : IAsyncDisposable
{
    private readonly IObservabilityConnection _connection;
    private readonly EventLog _log;
    private readonly ReconnectPolicy _policy;
    private CancellationTokenSource? _attempt;
    private ServerEndpoint _endpoint = new();
    private AccessKey? _key;
    private TaskCompletionSource? _wake;
    private int _failures;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConnectionSupervisor"/> class.
    /// </summary>
    /// <param name="connection">The transport.</param>
    /// <param name="log">The dashboard event log.</param>
    /// <param name="policy">The reconnect policy.</param>
    public ConnectionSupervisor(IObservabilityConnection connection, EventLog log, ReconnectPolicy policy)
    {
        _connection = connection;
        _log = log;
        _policy = policy;
        _connection.Disconnected += ON_DISCONNECTED;
    }

    /// <summary>Raised when <see cref="Status"/>, <see cref="Error"/> or <see cref="IsReconnecting"/> changes.</summary>
    public event Action? Changed;

    /// <summary>Raised when a connection is open and authorized, including after a reconnect.</summary>
    public event Action? Opened;

    /// <summary>Raised when sampling must stop because the connection is gone.</summary>
    public event Action? Closed;

    /// <summary>Gets the connection status.</summary>
    public ConnectionStatus Status { get; private set; }

    /// <summary>Gets the last connection or sampling error.</summary>
    public Notice? Error { get; private set; }

    /// <summary>Gets a value indicating whether an automatic reconnect is in progress.</summary>
    public bool IsReconnecting { get; private set; }

    /// <summary>
    /// Connects, replacing any current connection or attempt.
    /// </summary>
    /// <param name="endpoint">The server endpoint.</param>
    /// <param name="key">The access key.</param>
    /// <returns><see langword="true"/> when connected.</returns>
    public async Task<bool> ConnectAsync(ServerEndpoint endpoint, AccessKey key)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(key);
        CancellationToken ct = RESTART();
        _endpoint = endpoint;
        _key = null;
        return await TRY_OPEN(key, ct);
    }

    /// <summary>Marks the connection as failed without an attempt, for input that cannot be used.</summary>
    /// <param name="error">The reason shown to the user.</param>
    public void Reject(Notice error)
    {
        _ = RESTART();
        FAIL(error);
        Changed?.Invoke();
    }

    /// <summary>Disconnects and forgets the key.</summary>
    /// <returns>A task completing when disconnected.</returns>
    public async Task DisconnectAsync()
    {
        _ = RESTART();
        _key = null;
        await _connection.DisconnectAsync();
        Status = ConnectionStatus.Disconnected;
        Error = null;
        _log.Add(LogLevel.Info, new Notice(NoticeCode.Disconnected));
        Changed?.Invoke();
    }

    /// <summary>Records that a sample succeeded over this connection.</summary>
    public void ReportSuccess()
    {
        _failures = 0;
        if (Error is not null)
        {
            Error = null;
            Changed?.Invoke();
        }
    }

    /// <summary>Records that a sample failed; enough failures in a row reopen the connection.</summary>
    /// <param name="error">The reason.</param>
    public void ReportFailure(Notice error)
    {
        _failures++;
        Error = error;
        _log.Add(LogLevel.Warning, new Notice(NoticeCode.SampleFailed, error));
        if (Status == ConnectionStatus.Connected && (!_connection.IsConnected || _policy.IsLost(_failures)))
        {
            RECONNECT(error);
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// Ends the wait before the next reconnect attempt, for when the network or the user is back.
    /// </summary>
    public void RetryNow() => _wake?.TrySetResult();

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        _ = RESTART();
        _attempt?.Dispose();
        _connection.Disconnected -= ON_DISCONNECTED;
        await _connection.DisposeAsync();
    }

    // Cancels whatever is running and returns the token of the next attempt.
    private CancellationToken RESTART()
    {
        _attempt?.Cancel();
        _attempt?.Dispose();
        _attempt = new CancellationTokenSource();
        IsReconnecting = false;
        Closed?.Invoke();
        return _attempt.Token;
    }

    private async Task<bool> TRY_OPEN(AccessKey key, CancellationToken ct)
    {
        Error = null;
        Status = ConnectionStatus.Connecting;
        Changed?.Invoke();

        try
        {
            await _connection.ConnectAsync(_endpoint, key, status =>
            {
                if (!ct.IsCancellationRequested)
                {
                    Status = status;
                    Changed?.Invoke();
                }
            }, ct);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (!ct.IsCancellationRequested)
            {
                Notice reason = Notice.From(ex);
                FAIL(reason);
                _log.Add(LogLevel.Error, new Notice(NoticeCode.ConnectFailed, _endpoint, reason));
                Changed?.Invoke();
            }

            return false;
        }

        if (ct.IsCancellationRequested)
        {
            return false;
        }

        _key = key;
        _failures = 0;
        Status = ConnectionStatus.Connected;
        IsReconnecting = false;
        _log.Add(LogLevel.Info, new Notice(NoticeCode.Connected, _endpoint));
        Opened?.Invoke();
        Changed?.Invoke();
        return true;
    }

    private void ON_DISCONNECTED(Notice reason)
    {
        if (Status == ConnectionStatus.Connected)
        {
            RECONNECT(reason);
            Changed?.Invoke();
        }
    }

    private void RECONNECT(Notice reason)
    {
        CancellationToken ct = RESTART();
        FAIL(reason);
        if (_key is null)
        {
            return;
        }

        IsReconnecting = true;
        _log.Add(LogLevel.Warning, new Notice(NoticeCode.ConnectionLost, reason));
        _ = RECONNECT_LOOP(_key, ct);
    }

    private async Task RECONNECT_LOOP(AccessKey key, CancellationToken ct)
    {
        try
        {
            for (int attempt = 0; !ct.IsCancellationRequested; attempt++)
            {
                _wake = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _ = await Task.WhenAny(Task.Delay(_policy.DelayBefore(attempt), ct), _wake.Task);
                ct.ThrowIfCancellationRequested();
                if (await TRY_OPEN(key, ct))
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Replaced by another attempt, or disconnected by the user.
        }
    }

    private void FAIL(Notice error)
    {
        Status = ConnectionStatus.Faulted;
        Error = error;
    }
}
