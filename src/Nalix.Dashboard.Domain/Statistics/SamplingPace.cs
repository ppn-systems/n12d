// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Statistics;

/// <summary>
/// Follows the times of the samples and tells what is a pause in sampling: a step much longer than the usual one. Nobody
/// saw what happened meanwhile. Slow sampling is not a pause.
/// </summary>
internal struct SamplingPace
{
    // A step longer than this, and than this many times the usual step, is a pause and not the sampling interval.
    private const long MinPauseMs = 3000;
    private const int PauseSteps = 3;

    // The usual step is the longer of the last two: opening a view takes an extra sample, which cuts one step short.
    private long _last;
    private long _step;

    /// <summary>Gets the time of the sample read last, or 0 before the first.</summary>
    public long Previous { get; private set; }

    /// <summary>
    /// A pace that has read nothing yet. Before the first steps only the next ones can tell, and the shorter one is the
    /// interval.
    /// </summary>
    public static SamplingPace From(long first, long second, long third)
    {
        long step = Math.Min(second - first, third - second);
        return new SamplingPace { _last = step, _step = step };
    }

    /// <summary>Reads the next sample. True if there was a pause before it.</summary>
    public bool Next(long time)
    {
        bool paused = false;
        if (Previous > 0)
        {
            paused = IsPause(time);
            long elapsed = time - Previous;
            _step = Math.Max(_last, elapsed);
            _last = elapsed;
        }

        Previous = time;
        return paused;
    }

    /// <summary>True if the time from the sample read last to <paramref name="time"/> is a pause.</summary>
    public readonly bool IsPause(long time) => time - Previous > Math.Max(MinPauseMs, PauseSteps * _step);
}
