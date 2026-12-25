// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace Nalix.Dashboard.E2E.Tests.TestSupport;

/// <summary>
/// The fake Nalix server (<c>tests/Nalix.Dashboard.FakeServer</c>) in a process of its own, so that a test can take it
/// away and bring it back.
/// </summary>
internal sealed class FakeServerProcess : IAsyncDisposable
{
    private const int StartAttempts = 5;
    private static readonly TimeSpan s_startTimeout = TimeSpan.FromSeconds(60);

    private readonly string _home = Directory.CreateTempSubdirectory("n12d-e2e-").FullName;
    private int? _connections;
    private Process? _process;

    /// <summary>Gets or sets the dot paths of the reports it leaves out, from the next start on.</summary>
    public IReadOnlyList<string> Without { get; set; } = [];

    /// <summary>Gets or sets the values it sends instead of those in the file, each as <c>path=json</c>, from the next start on.</summary>
    public IReadOnlyList<string> Values { get; set; } = [];

    /// <summary>Gets the access key, made for this run.</summary>
    public string Key { get; } = RandomNumberGenerator.GetHexString(64, lowercase: true);

    /// <summary>Gets the port; it stays the same after a restart.</summary>
    public int Port { get; private set; }

    /// <summary>Starts a server on a free port.</summary>
    /// <param name="connections">The number of connections it reports; the usual 1,284 when omitted.</param>
    /// <param name="without">Dot paths of the reports it leaves out.</param>
    /// <param name="values">Values it sends instead of those in the file, each as <c>path=json</c>.</param>
    /// <returns>The running server.</returns>
    public static async Task<FakeServerProcess> StartAsync(int? connections = null, IReadOnlyList<string>? without = null, IReadOnlyList<string>? values = null)
    {
        FakeServerProcess server = new() { _connections = connections, Without = without ?? [], Values = values ?? [] };
        for (int attempt = 1; ; attempt++)
        {
            // Another program can take the port between finding and using it.
            server.Port = FreePort();
            try
            {
                await server.RestartAsync();
                return server;
            }
            catch (InvalidOperationException) when (attempt < StartAttempts)
            {
            }
            catch
            {
                await server.DisposeAsync();
                throw;
            }
        }
    }

    /// <summary>
    /// Finds a port nothing listens on. It is outside the range from which systems hand out ports themselves, so that
    /// nothing takes it while the server is away.
    /// </summary>
    /// <returns>The port.</returns>
    public static int FreePort()
    {
        while (true)
        {
            int port = RandomNumberGenerator.GetInt32(20_000, 32_000);
            try
            {
                using TcpListener listener = new(IPAddress.Loopback, port);
                listener.Start();
                return port;
            }
            catch (SocketException)
            {
                // Taken: try another one.
            }
        }
    }

    /// <summary>Starts the server again after <see cref="KillAsync"/>, with the same port and key.</summary>
    /// <returns>A task completing when it accepts connections.</returns>
    public async Task RestartAsync()
    {
        await KillAsync();

        ProcessStartInfo start = new(System.Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            ArgumentList = { Paths.FakeServer, Port.ToString(CultureInfo.InvariantCulture) },
            Environment = { ["N12D_FAKE_KEY"] = Key, ["NALIX_BASE_PATH"] = _home },
        };

        if (_connections is { } connections)
        {
            start.Environment["N12D_FAKE_CONNECTIONS"] = connections.ToString(CultureInfo.InvariantCulture);
        }

        start.Environment["N12D_FAKE_WITHOUT"] = string.Join(',', Without);
        start.Environment["N12D_FAKE_VALUES"] = string.Join(',', Values);

        TaskCompletionSource<bool> ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ConcurrentQueue<string> output = new();
        Process process = new() { StartInfo = start, EnableRaisingEvents = true };
        process.Exited += (_, _) => ready.TrySetResult(false);
        process.OutputDataReceived += (_, line) => READ(line.Data);
        process.ErrorDataReceived += (_, line) => READ(line.Data);
        _process = process;
        _ = process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        if (!await ready.Task.WaitAsync(s_startTimeout))
        {
            throw new InvalidOperationException("The fake server did not start:\n" + string.Join('\n', output));
        }

        void READ(string? line)
        {
            if (line is null)
            {
                return;
            }

            output.Enqueue(line);
            if (line.StartsWith("READY", StringComparison.Ordinal))
            {
                _ = ready.TrySetResult(true);
            }
        }
    }

    /// <summary>Ends the server at once, without a goodbye to its clients.</summary>
    /// <returns>A task completing when the process is gone.</returns>
    public async Task KillAsync()
    {
        if (_process is not { } process)
        {
            return;
        }

        _process = null;
        process.Kill(entireProcessTree: true);
        await process.WaitForExitAsync();
        process.Dispose();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await KillAsync();
        Directory.Delete(_home, recursive: true);
    }
}
