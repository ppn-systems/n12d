// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Domain.Statistics;

/// <summary>
/// Checks a metric against a limit the user set.
/// </summary>
/// <remarks>
/// <para>
/// It is hard to start a breach and harder to end one. To start, every sample must be past the limit for the whole hold,
/// two of them at least. To end, <see cref="CalmSamples"/> samples in a row must be back within it, so a value that
/// hovers around the limit is one breach and not many.
/// </para>
/// <para>
/// A breach that had samples within the limit in it is told as one that went on and off.
/// </para>
/// <para>
/// Missing and NaN samples say nothing: they neither start nor end a breach. A pause in sampling much longer than the
/// interval ends the run, because nobody saw what happened meanwhile.
/// </para>
/// <para>
/// A rule reports one finding: the breach going on now, dated to the latest sample, or else the last one for
/// <see cref="RememberMs"/> after it ended.
/// </para>
/// </remarks>
public sealed class LimitDetector
{
    /// <summary>The samples within the limit, in a row, that end a breach.</summary>
    public const int CalmSamples = 3;

    /// <summary>How long a breach is still reported after it ended, in milliseconds.</summary>
    public const long RememberMs = 5 * 60_000;

    /// <summary>
    /// Appends a <see cref="FindingKind.Limit"/> finding if the rule is breached, or was a short while ago.
    /// </summary>
    /// <param name="rule">The rule. One that is off reports nothing.</param>
    /// <param name="history">The metric history.</param>
    /// <param name="output">The list that receives the finding.</param>
    public void Detect(MetricRule rule, MetricHistory history, List<DiagnosticFinding> output)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(output);

        if (!rule.Enabled || history.Get(rule.Metric) is not { Count: > 0 } series)
        {
            return;
        }

        using SeriesCopy samples = new(series);
        ReadOnlySpan<long> times = samples.Times;
        ReadOnlySpan<double> values = samples.Values;
        Run run = default;
        Run ended = default;
        int previous = -1;
        long previousTime = 0;
        long step = 0;

        for (int i = 0; i < values.Length; i++)
        {
            double value = values[i];
            if (!double.IsFinite(value))
            {
                continue;
            }

            long time = times[i];
            long elapsed = time - previousTime;
            if (previous >= 0 && SamplingPace.MayBePause(elapsed, step) && SamplingPace.IsPause(times, values, previous, time))
            {
                ended = run.Held ? run : ended;
                run = default;
            }

            step = previous < 0 ? 0 : elapsed;
            previous = i;
            previousTime = time;

            if (rule.IsBreachedBy(value))
            {
                run.Add(time, value, rule);
            }
            else if (!run.Held)
            {
                run = default;
            }
            else if (++run.Calm == CalmSamples)
            {
                ended = run;
                run = default;
            }
        }

        // A hold longer than the kept history can never be seen in full; a breach that fills the history is the most
        // there will ever be, and staying silent about it would be worse than reporting it early.
        bool fillsHistory = series.Count == series.Capacity && run.Samples == series.Count;
        bool current = (run.Held || fillsHistory) && previous >= 0 && !SamplingPace.IsPause(times, values, previous, history.LatestTime);
        Run found = current || run.Held ? run : ended;
        if (found.Samples > 0 && history.LatestTime - found.Last <= RememberMs)
        {
            output.Add(CREATE_FINDING(rule, found, current, times[previous]));
        }
    }

    // "Above the limit for the last five minutes, now 95 %" is only true if no sample since it began was within the limit.
    // Otherwise the sentence says that it went on and off, and gives the worst value.
    private static DiagnosticFinding CREATE_FINDING(MetricRule rule, Run run, bool current, long latestSample)
    {
        bool above = rule.Direction == RuleDirection.Above;

        // What came after an ended breach is no part of it.
        bool onAndOff = run.Broken || (current && run.Calm > 0);
        NoticeCode code = (current, onAndOff) switch
        {
            (true, false) => above ? NoticeCode.AboveLimit : NoticeCode.BelowLimit,
            (true, true) => above ? NoticeCode.AboveLimitOnAndOff : NoticeCode.BelowLimitOnAndOff,
            (false, false) => above ? NoticeCode.WasAboveLimit : NoticeCode.WasBelowLimit,
            (false, true) => above ? NoticeCode.WasAboveLimitOnAndOff : NoticeCode.WasBelowLimitOnAndOff
        };
        Notice message = new(
            code,
            new Quantity(rule.Metric, current && !onAndOff ? run.Latest : run.Worst),
            new Quantity(rule.Metric, rule.Limit),
            new Quantity("DurationMs", (current && onAndOff ? latestSample : run.Last) - run.First));

        return new DiagnosticFinding(FindingKind.Limit, rule.Severity, rule.Metric, message, Math.Abs(run.Worst - rule.Limit), run.Last) { Since = run.First };
    }

    // Samples past the limit, from the first to the last one.
    private struct Run
    {
        public long First;
        public long Last;
        public double Latest;
        public double Worst;
        public int Samples;
        public bool Held;
        public int Calm;    // samples within the limit since the last one past it
        public bool Broken; // some lie between the first and the last one past it

        public void Add(long time, double value, MetricRule rule)
        {
            if (Samples++ == 0)
            {
                First = time;
                Worst = value;
            }

            Broken |= Calm > 0;
            Calm = 0;
            Last = time;
            Latest = value;
            Worst = rule.Direction == RuleDirection.Above ? Math.Max(Worst, value) : Math.Min(Worst, value);
            Held |= Samples > 1 && time - First >= rule.HoldSeconds * 1000L;
        }
    }
}
