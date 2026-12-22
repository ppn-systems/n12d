// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Application.Sampling;

/// <summary>
/// Runs an action immediately and then at a fixed interval until stopped. Runs never overlap.
/// </summary>
/// <param name="tick">The action.</param>
public sealed class SamplingLoop(Func<CancellationToken, Task> tick) : IDisposable
{
    private CancellationTokenSource? _cts;

    /// <summary>Gets or sets a value indicating whether ticks are skipped.</summary>
    public bool IsPaused { get; set; }

    /// <summary>Starts the loop, replacing a running one.</summary>
    /// <param name="interval">The time between ticks.</param>
    public void Start(TimeSpan interval)
    {
        Stop();
        _cts = new CancellationTokenSource();
        _ = RUN(interval, _cts.Token);
    }

    /// <summary>Stops the loop and cancels a tick in progress.</summary>
    public void Stop()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    /// <inheritdoc/>
    public void Dispose() => Stop();

    private async Task RUN(TimeSpan interval, CancellationToken ct)
    {
        using PeriodicTimer timer = new(interval);
        try
        {
            do
            {
                if (!IsPaused)
                {
                    await tick(ct);
                }
            }
            while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException)
        {
            // Stopped.
        }
    }
}
