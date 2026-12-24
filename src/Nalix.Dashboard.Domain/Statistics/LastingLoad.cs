// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Statistics;

/// <summary>
/// The stretches of an incident in which a metric stayed at or above a limit.
/// </summary>
/// <remarks>
/// A window begins and ends at a sample at or above the limit, is the shortest such run that is long enough in time and in
/// samples, and has four samples in five at or above the limit. A stretch begins where the values went over the limit
/// before its first window; windows that overlap or touch are one stretch. Neither reaches across a pause in sampling, and
/// NaN samples say nothing.
/// </remarks>
/// <param name="First">The index of the first sample of the first stretch.</param>
/// <param name="Last">The index of the last sample of the last stretch.</param>
/// <param name="DurationMs">The lengths of the stretches added up, without the time between them.</param>
/// <param name="Mean">The mean of all samples inside the stretches, dips included.</param>
internal readonly record struct LastingLoad(int First, int Last, long DurationMs, double Mean)
{
    /// <summary>Slow sampling still needs this many samples.</summary>
    public const int MinSamples = 5;

    // Lasting load may dip.
    private const double Share = 0.8;

    /// <summary>Looks for lasting load between two samples, in one pass.</summary>
    /// <remarks>
    /// The window and the stretches are locals of one loop: it runs for every sample in the WebAssembly interpreter, where a
    /// call or a field costs as much as the work itself.
    /// </remarks>
    public static LastingLoad? Find(ReadOnlySpan<long> times, ReadOnlySpan<double> values, int start, int last, double limit, long lengthMs)
    {
        // The window ends at the sample read. Its edge is the latest sample from which on there is enough time and enough
        // samples; it only moves forward. The window begins at the anchor: the last sample at or above the limit at or
        // before the edge. runStart is where the values went over the limit, in the unbroken run that leads to the anchor.
        int edge = 0;
        int size = 0;    // samples from the edge on
        int above = 0;   // of those, at or above the limit
        int anchor = -1;
        int behind = 0;  // samples after the anchor, up to the edge
        int runStart = 0;
        bool edgeHigh = false;
        int previous = -1;
        long previousTime = 0;
        long step = 0;   // the one before this sample

        // The stretches: where the first began, and the latest one.
        int first = -1;
        int from = 0;
        int to = 0;
        long closedMs = 0;
        int count = 0;
        double sum = 0;

        for (int i = start; i <= last; i++)
        {
            double value = values[i];
            if (!double.IsFinite(value))
            {
                continue;
            }

            long time = times[i];
            bool high = value >= limit;
            long elapsed = time - previousTime;
            if (previous < 0 || (SamplingPace.MayBePause(elapsed, step) && SamplingPace.IsPause(times, values, previous, time)))
            {
                edge = runStart = i;
                size = above = behind = 0;
                anchor = high ? i : -1;
                edgeHigh = high;
            }

            step = previous < 0 ? 0 : elapsed;
            previous = i;
            previousTime = time;
            size++;
            if (high)
            {
                above++;
            }

            while (size > MinSamples)
            {
                int next = edge + 1;
                double passed = values[next];
                while (!double.IsFinite(passed))
                {
                    passed = values[++next];
                }

                if (time - times[next] < lengthMs)
                {
                    break;
                }

                size--;
                if (edgeHigh)
                {
                    above--;
                }

                edge = next;
                if (passed >= limit)
                {
                    runStart = edgeHigh ? runStart : next;
                    anchor = next;
                    behind = 0;
                    edgeHigh = true;
                }
                else
                {
                    behind++;
                    edgeHigh = false;
                }
            }

            // Behind the edge only the anchor is above the limit.
            if (!high || anchor < 0 || time - times[anchor] < lengthMs || size + behind < MinSamples
                || above + (behind > 0 ? 1 : 0) < (size + behind) * Share)
            {
                continue;
            }

            // Windows that overlap or touch are one stretch, so only its end moves. One that is over is added up.
            if (first < 0 || runStart > to)
            {
                if (first < 0)
                {
                    first = runStart;
                }
                else
                {
                    closedMs += times[to] - times[from];
                    ADD_UP(values[from..(to + 1)], ref sum, ref count);
                }

                from = runStart;
            }

            to = i;
        }

        if (first < 0)
        {
            return null;
        }

        ADD_UP(values[from..(to + 1)], ref sum, ref count);

        // The average of a noisy stretch has no decimals worth reading, and half a queued item does not exist.
        double mean = sum / count;
        return new LastingLoad(first, to, closedMs + times[to] - times[from], Math.Round(mean, mean < 10 ? 1 : 0));
    }

    private static void ADD_UP(ReadOnlySpan<double> stretch, ref double sum, ref int count)
    {
        foreach (double value in stretch)
        {
            if (double.IsFinite(value))
            {
                sum += value;
                count++;
            }
        }
    }
}
