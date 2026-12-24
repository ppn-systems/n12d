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
    public static LastingLoad? Find(ReadOnlySpan<long> times, ReadOnlySpan<double> values, int start, int last, double limit, long lengthMs)
    {
        SamplingPace pace = PACE_BEFORE(times, values, start);
        Window window = default;
        Stretches stretches = default;
        bool begun = false;
        for (int i = start; i <= last; i++)
        {
            if (!double.IsFinite(values[i]))
            {
                continue;
            }

            if (pace.Next(times[i]) || !begun)
            {
                window = new Window(i, values[i] >= limit);
                begun = true;
            }

            if (window.Slide(times, values, i, limit, lengthMs))
            {
                stretches.Add(times, values, window.RunStart, i);
            }
        }

        return stretches.Total(times);
    }

    // The pace remembers two steps, so the three samples before the incident tell what the whole series would.
    private static SamplingPace PACE_BEFORE(ReadOnlySpan<long> times, ReadOnlySpan<double> values, int start)
    {
        SamplingPace pace = times.Length > 2 ? SamplingPace.From(times[0], times[1], times[2]) : default;
        int from = start;
        for (int seen = 0; from > 0 && seen < 3; from--)
        {
            seen += double.IsFinite(values[from - 1]) ? 1 : 0;
        }

        for (int i = from; i < start; i++)
        {
            if (double.IsFinite(values[i]))
            {
                _ = pace.Next(times[i]);
            }
        }

        return pace;
    }

    // The shortest window that ends at the sample read last. Its edge is the latest sample from which on there is enough
    // time and enough samples; it only moves forward. The window begins at the anchor: the last sample at or above the
    // limit at or before the edge.
    private struct Window(int first, bool above)
    {
        private int _edge = first;
        private int _size;      // samples from the edge on
        private int _above;     // of those, at or above the limit
        private int _anchor = above ? first : -1;
        private int _behind;    // samples after the anchor, up to the edge

        /// <summary>Where the values went over the limit, in the unbroken run that leads to the anchor.</summary>
        public int RunStart { get; private set; } = first;

        /// <summary>Takes in the sample at <paramref name="end"/>. True if the window that ends there is mostly above the limit.</summary>
        public bool Slide(ReadOnlySpan<long> times, ReadOnlySpan<double> values, int end, double limit, long lengthMs)
        {
            bool high = values[end] >= limit;
            _size++;
            _above += high ? 1 : 0;
            while (_size > MinSamples)
            {
                int next = _edge + 1;
                while (!double.IsFinite(values[next]))
                {
                    next++;
                }

                if (times[end] - times[next] < lengthMs)
                {
                    break;
                }

                bool leaving = values[_edge] >= limit;
                _size--;
                _above -= leaving ? 1 : 0;
                _edge = next;
                if (values[next] >= limit)
                {
                    RunStart = leaving ? RunStart : next;
                    _anchor = next;
                    _behind = 0;
                }
                else
                {
                    _behind++;
                }
            }

            if (!high || _anchor < 0 || times[end] - times[_anchor] < lengthMs)
            {
                return false;
            }

            // Behind the edge only the anchor is above the limit.
            int size = _size + _behind;
            return size >= MinSamples && _above + (_behind > 0 ? 1 : 0) >= size * Share;
        }
    }

    // Joins the windows to stretches and adds up what is in them.
    private struct Stretches
    {
        private int _first;
        private int _from;      // of the latest stretch
        private int _last;
        private int _next;      // the first sample of the latest stretch that is not added up yet
        private int _count;
        private long _closedMs; // of the stretches before the latest
        private double _sum;

        public void Add(ReadOnlySpan<long> times, ReadOnlySpan<double> values, int from, int to)
        {
            if (_count == 0 || from > _last)
            {
                _first = _count == 0 ? from : _first;
                _closedMs += _count == 0 ? 0 : times[_last] - times[_from];
                _from = _next = from;
            }

            for (; _next <= to; _next++)
            {
                if (double.IsFinite(values[_next]))
                {
                    _sum += values[_next];
                    _count++;
                }
            }

            _last = to;
        }

        public readonly LastingLoad? Total(ReadOnlySpan<long> times)
        {
            if (_count == 0)
            {
                return null;
            }

            // The average of a noisy stretch has no decimals worth reading, and half a queued item does not exist.
            double mean = _sum / _count;
            return new LastingLoad(_first, _last, _closedMs + times[_last] - times[_from], Math.Round(mean, mean < 10 ? 1 : 0));
        }
    }
}
