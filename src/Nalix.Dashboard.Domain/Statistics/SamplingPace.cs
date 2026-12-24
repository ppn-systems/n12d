// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Statistics;

/// <summary>
/// Tells what is a pause in sampling: a step much longer than the usual one. Nobody saw what happened meanwhile. Slow
/// sampling is not a pause.
/// </summary>
internal static class SamplingPace
{
    // A step longer than this, and than this many times the usual step, is a pause and not the sampling interval.
    private const long MinPauseMs = 3000;
    private const int PauseSteps = 3;

    // The usual step is the longest of this many before: opening a view takes an extra sample, which cuts one step short.
    private const int StepsLookedBack = 2;

    /// <summary>
    /// The part of the rule that needs no looking back, for a loop to ask before <see cref="IsPause"/>: nearly every step
    /// ends here, and a call with the series costs more than the rest of the loop.
    /// </summary>
    /// <param name="elapsed">The time since the sample read last.</param>
    /// <param name="step">A step the usual one is taken from, such as the one before; 0 if none is known.</param>
    public static bool MayBePause(long elapsed, long step) => elapsed > MinPauseMs && elapsed > PauseSteps * step;

    /// <summary>
    /// True if the time from the sample at <paramref name="previous"/> to <paramref name="time"/> is a pause. Samples
    /// whose value says nothing are no samples here.
    /// </summary>
    /// <param name="times">The times of the whole series.</param>
    /// <param name="values">Its values.</param>
    /// <param name="previous">The index of the sample read last.</param>
    /// <param name="time">The time of the sample after it, or the time that has come.</param>
    public static bool IsPause(ReadOnlySpan<long> times, ReadOnlySpan<double> values, int previous, long time)
    {
        long elapsed = time - times[previous];
        return MayBePause(elapsed, 0) && IS_LONGER_THAN_USUAL(times, values, previous, elapsed);
    }

    private static bool IS_LONGER_THAN_USUAL(ReadOnlySpan<long> times, ReadOnlySpan<double> values, int previous, long elapsed)
    {
        int later = previous;
        int steps = 0;
        for (int i = previous - 1; i >= 0 && steps < StepsLookedBack; i--)
        {
            if (!double.IsFinite(values[i]))
            {
                continue;
            }

            // Slow sampling is told by the first step already.
            if (elapsed <= PauseSteps * (times[later] - times[i]))
            {
                return false;
            }

            later = i;
            steps++;
        }

        // At the start of a series only the next steps can tell, and the shorter one is the interval.
        return steps == StepsLookedBack || times.Length <= 2
            || elapsed > PauseSteps * Math.Min(times[1] - times[0], times[2] - times[1]);
    }
}
