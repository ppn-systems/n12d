// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// Knows when the server restarted, for as long as the history lives: a restart is noted as it happens, so no ring of
/// samples can forget it.
/// </summary>
/// <remarks>
/// After a restart the server has been up for less than the time that passed since the previous sample. That the uptime
/// fell would miss a restart in a long gap, and would take a correction of the server's clock for one.
/// </remarks>
internal sealed class ServerRestarts
{
    // The times of the samples that revealed a restart, ascending.
    private readonly List<long> _times = [];
    private long? _previous;

    /// <summary>Takes in the uptime of a sample.</summary>
    /// <param name="time">The sample time, Unix milliseconds.</param>
    /// <param name="uptimeMs">How long the server had been running.</param>
    public void Observe(long time, double uptimeMs)
    {
        if (uptimeMs < time - _previous)
        {
            _times.Add(time);
        }

        _previous = time;
    }

    /// <summary>Tells whether the server restarted between two samples.</summary>
    /// <param name="since">The time of the earlier sample.</param>
    /// <param name="until">The time of the later one.</param>
    /// <returns><see langword="true"/> when a sample after the first, up to the second, revealed a restart.</returns>
    public bool Between(long since, long until)
    {
        int found = _times.BinarySearch(since);
        int next = found >= 0 ? found + 1 : ~found;
        return next < _times.Count && _times[next] <= until;
    }
}
