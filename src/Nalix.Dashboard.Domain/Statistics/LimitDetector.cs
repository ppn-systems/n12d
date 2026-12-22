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

    // A step longer than this, and than this many times the usual step, is a pause and not the sampling interval.
    private const long MinPauseMs = 3000;
    private const int PauseSteps = 3;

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

        IReadOnlyList<long> times = series.Times;
        IReadOnlyList<double> values = series.Values;
        Run run = default;
        Run ended = default;
        int calm = 0;
        long previous = 0;

        // The usual step is the longer of the last two: opening a view takes an extra sample, which cuts one step short.
        // At the start only the next steps can tell, and the shorter one is the interval.
        long last = series.Count > 2 ? Math.Min(times[1] - times[0], times[2] - times[1]) : 0;
        long step = last;

        for (int i = 0; i < series.Count; i++)
        {
            double value = values[i];
            if (!double.IsFinite(value))
            {
                continue;
            }

            long time = times[i];
            if (previous > 0)
            {
                if (IS_PAUSE(time - previous, step))
                {
                    ended = run.Held ? run : ended;
                    run = default;
                }

                step = Math.Max(last, time - previous);
                last = time - previous;
            }

            previous = time;
            if (rule.IsBreachedBy(value))
            {
                run.Add(time, value, rule);
                calm = 0;
            }
            else if (!run.Held)
            {
                run = default;
            }
            else if (++calm == CalmSamples)
            {
                ended = run;
                run = default;
            }
        }

        // A hold longer than the kept history can never be seen in full; a breach that fills the history is the most
        // there will ever be, and staying silent about it would be worse than reporting it early.
        bool fillsHistory = series.Count == series.Capacity && run.Samples == series.Count;
        bool current = (run.Held || fillsHistory) && !IS_PAUSE(history.LatestTime - previous, step);
        Run found = current || run.Held ? run : ended;
        if (found.Samples > 0 && history.LatestTime - found.Last <= RememberMs)
        {
            output.Add(CREATE_FINDING(rule, found, current));
        }
    }

    private static bool IS_PAUSE(long elapsed, long step) => elapsed > Math.Max(MinPauseMs, PauseSteps * step);

    private static DiagnosticFinding CREATE_FINDING(MetricRule rule, Run run, bool current)
    {
        bool above = rule.Direction == RuleDirection.Above;
        NoticeCode code = current
            ? above ? NoticeCode.AboveLimit : NoticeCode.BelowLimit
            : above ? NoticeCode.WasAboveLimit : NoticeCode.WasBelowLimit;
        Notice message = new(
            code,
            new Quantity(rule.Metric, current ? run.Latest : run.Worst),
            new Quantity(rule.Metric, rule.Limit),
            new Quantity("DurationMs", run.Last - run.First));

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

        public void Add(long time, double value, MetricRule rule)
        {
            if (Samples++ == 0)
            {
                First = time;
                Worst = value;
            }

            Last = time;
            Latest = value;
            Worst = rule.Direction == RuleDirection.Above ? Math.Max(Worst, value) : Math.Min(Worst, value);
            Held |= Samples > 1 && time - First >= rule.HoldSeconds * 1000L;
        }
    }
}
