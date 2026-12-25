// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// How fast a counter grows, as a series of its own beside the totals.
/// </summary>
/// <remarks>
/// Each value covers the last ten seconds, or the last minute for a counter that grows by less than one a second:
/// four events a minute are "4 a minute", not a row of zeros with a spike of 60 now and then. Bytes and time are amounts,
/// not events, and are always read per second. A total that goes
/// backwards, a restart of the server, a clock of the server that was set back, or a stretch without samples, starts
/// afresh.
/// </remarks>
public sealed class CounterRate
{
    private const long FastWindowMs = 10_000;
    private const long SlowWindowMs = 60_000;

    // A single event in the first seconds of a minute would read as a rush.
    private const long SlowMinimumMs = 15_000;

    // The lifetime average decides the pace; it has to cross by a factor of two to change it, so the unit never flickers.
    private const double SlowPerSecond = 1;
    private const double Hysteresis = 2;

    private readonly MetricSeries _total;
    private readonly SectionAnswers _answers;
    private readonly ServerRestarts _restarts;
    private readonly bool _isAmount;
    private long _next;
    private long _anchor = -1;
    private bool _resumed;
    private bool _decided;

    internal CounterRate(MetricSeries total, SectionAnswers answers, ServerRestarts restarts)
    {
        _total = total;
        _answers = answers;
        _restarts = restarts;
        _isAmount = MetricUnit.Of(total.Path) is "bytes" or "ms";
        PerSecond = new MetricSeries(total.Path, total.Capacity);
    }

    /// <summary>Gets the rate, always in units per second.</summary>
    public MetricSeries PerSecond { get; }

    /// <summary>Gets a value indicating whether the counter is slow enough to be read per minute.</summary>
    public bool IsSlow { get; private set; }

    /// <summary>Gets a value indicating whether the latest rate is that of now: of the latest total, which is current.</summary>
    public bool IsCurrent => _answers.IsCurrent(_total) && PerSecond.Count > 0 && PerSecond.LatestTime == _total.LatestTime;

    /// <summary>Gets the total as it is now, or NaN when it is not known.</summary>
    public double Total => _answers.IsCurrent(_total) ? _total.Latest : double.NaN;

    /// <summary>Takes in the totals recorded since the last call.</summary>
    /// <param name="uptimeMs">How long the server has been running, or NaN.</param>
    internal void Update(double uptimeMs)
    {
        if (_next == _total.Added)
        {
            return;
        }

        DECIDE(uptimeMs);
        long oldest = _total.Added - _total.Count;
        if (_next <= oldest)
        {
            _next = oldest;
            _anchor = -1;
        }

        for (; _next < _total.Added; _next++)
        {
            STEP(_next, oldest);
        }
    }

    private void DECIDE(double uptimeMs)
    {
        if (_isAmount || !(uptimeMs > 0))
        {
            return;
        }

        double lifetime = _total.Latest / uptimeMs * 1000;
        double limit = !_decided ? SlowPerSecond : IsSlow ? SlowPerSecond * Hysteresis : SlowPerSecond / Hysteresis;
        IsSlow = lifetime < limit;
        _decided = true;
    }

    private void STEP(long number, long oldest)
    {
        (long time, double value) = _total.At(number);
        if (_anchor < 0 || _total.IsBreak(number) || value < _total.At(number - 1).Value
            || time <= _total.At(number - 1).Time || _restarts.Between(_total.At(number - 1).Time, time))
        {
            _anchor = number;
            _resumed = true;
            return;
        }

        long window = IsSlow ? SlowWindowMs : FastWindowMs;
        _anchor = Math.Max(_anchor, oldest);
        while (_anchor + 1 < number && _total.At(_anchor + 1).Time <= time - window)
        {
            _anchor++;
        }

        (long since, double before) = _total.At(_anchor);
        long elapsed = time - since;
        if (elapsed <= 0 || (IsSlow && elapsed < SlowMinimumMs))
        {
            return;
        }

        PerSecond.Add(time, (value - before) / elapsed * 1000, _resumed);
        _resumed = false;
    }
}
