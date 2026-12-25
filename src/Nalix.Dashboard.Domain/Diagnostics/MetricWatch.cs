// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.Domain.Statistics;

namespace Nalix.Dashboard.Domain.Diagnostics;

/// <summary>
/// Looks for one kind of incident in a series and appends what it finds.
/// </summary>
/// <param name="metric">The metric path.</param>
/// <param name="times">The sample times, Unix milliseconds.</param>
/// <param name="values">The sample values.</param>
/// <param name="output">Receives the findings.</param>
internal delegate void Detect(string metric, ReadOnlySpan<long> times, ReadOnlySpan<double> values, List<DiagnosticFinding> output);

/// <summary>
/// What is looked for in one metric.
/// </summary>
/// <param name="Metric">The metric path.</param>
/// <param name="Detect">The detector, with the limits of that metric.</param>
/// <param name="IsWarmUp">Whether the metric climbs by itself after a start, so that it means nothing before the server is warm.</param>
internal sealed record MetricWatch(string Metric, Detect Detect, bool IsWarmUp = false)
{
    private const double MiB = 1024 * 1024;

    /// <summary>
    /// Gets every watch.
    /// </summary>
    /// <remarks>
    /// <para>Load. CPU: 80 % leaves no room for a peak, at 90 % requests queue. Round trip: a second is noticed by everyone, two
    /// feel broken, and three times the usual tells trouble from distance. Queues: a hundred waiting items that do not drain
    /// are a backlog on any machine, a thousand are seconds of work. GC pauses: a fifth of the time lost is worth fixing, but
    /// the server still runs.</para>
    /// <para>Handler time: a handler that waits holds up the packets behind it, so a P95 of 100 ms is felt and one of a second
    /// stalls the queue; three times the usual tells that from handlers which always take long. The server takes P95 over one
    /// to two minutes, and of fewer than 20 packets it is the slowest one, so one slow packet can be the P95 for a good two
    /// minutes and two of them for four. It must stay high for six minutes: the four samples in five that lasting load takes
    /// are more than two slow packets can fill.</para>
    /// <para>Occurrences. Five errors that keep coming are a pattern, one a second is a failure. Dropping packets is also how a
    /// limiter works, so drops need ten times as many.</para>
    /// <para>Climbs. Memory: 128 MiB and a quarter more than before, or 512 MiB on a large one; critical once it has doubled by
    /// 256 MiB. A heap that waits for its next full collection climbs as steadily as a leak, by tens of MiB in ten minutes, so
    /// nothing smaller can be told from its rhythm.</para>
    /// <para>Bursts of allocation, traffic, collections and connections are what a server is for. They are only mentioned, and
    /// so are answers that are slow now and then: that is measured from the browser, and the way there is rarely the server's doing.</para>
    /// </remarks>
    public static IReadOnlyList<MetricWatch> All { get; } =
    [
        new(MetricPaths.CpuPercent, new LoadDetector(warning: 80, critical: 90).Detect),
        new(MetricPaths.RoundTripMs, new LoadDetector(warning: 1000, critical: 2000, timesUsual: 3, mentionsPeaks: false).Detect),
        new("Process.GcPauseTimePercent", new LoadDetector(warning: 20, critical: double.PositiveInfinity).Detect),
        new("Process.ThreadPoolPendingItems", new LoadDetector(warning: 100, critical: 1000).Detect),
        new("Dispatch.TotalPackets", new LoadDetector(warning: 100, critical: 1000).Detect),
        new(HandlerTimes.P95Path, new LoadDetector(warning: 100, critical: 1000, timesUsual: 3, mentionsPeaks: false, warningMs: 360_000, criticalMs: 360_000).Detect),

        new("Dispatch.PipelineMetrics.TotalErrors", new RecurrenceDetector(warning: 5, criticalPerMinute: 60).Detect),
        new("Dispatch.PipelineMetrics.TotalDropped", new RecurrenceDetector(warning: 50, criticalPerMinute: 600).Detect),
        new("Connections.TotalPacketsDropped", new RecurrenceDetector(warning: 50, criticalPerMinute: 600).Detect),

        new("Process.ThreadPoolPendingItems", new TrendDetector(minGrowth: 20, minRelativeGrowth: 1).Detect),
        new("Dispatch.TotalPackets", new TrendDetector(minGrowth: 20, minRelativeGrowth: 1).Detect),
        new("Process.ManagedHeapBytes", new TrendDetector(128 * MiB, 0.25, 512 * MiB, 256 * MiB).Detect, IsWarmUp: true),
        new("Process.WorkingSetBytes", new TrendDetector(128 * MiB, 0.25, 512 * MiB, 256 * MiB).Detect, IsWarmUp: true),
        new("Process.ThreadPoolThreads", new TrendDetector(minGrowth: 16, minRelativeGrowth: 0.5).Detect, IsWarmUp: true),
        new("Process.ActiveTimers", new TrendDetector(minGrowth: 500, minRelativeGrowth: 0.5).Detect, IsWarmUp: true),
        new("Tasks.Process.Handles", new TrendDetector(minGrowth: 200, minRelativeGrowth: 0.25).Detect, IsWarmUp: true),

        new(MetricPaths.RoundTripMs, new SpikeDetector(minRise: 400, factor: 3, reach: 0.6, repeated: NoticeCode.SlowAnswers).Detect),
        new(MetricPaths.AllocationBytesPerSecond, new SpikeDetector(minRise: 32 * MiB).Detect),
        new(MetricPaths.GcPerSecond, new SpikeDetector(minRise: 5).Detect),
        new("Connections.EgressBytesPerSecond", new SpikeDetector(minRise: MiB).Detect),
        new("Connections.IngressBytesPerSecond", new SpikeDetector(minRise: MiB).Detect),
        new("Connections.TotalConnections", new SpikeDetector(minRise: 20, factor: 2, falls: true).Detect),
    ];
}
