// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.History;
using Nalix.Dashboard.Domain.History.Export;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Application.History.Export;

/// <summary>
/// The choices of an export and what they amount to. It keeps them from one export to the next.
/// </summary>
/// <param name="clock">Tells the time and the local time zone.</param>
public sealed class HistoryExportForm(TimeProvider clock)
{
    private static readonly long[] s_steps = [60_000, 300_000, 3_600_000];

    private readonly HashSet<MetricGroup> _groups = [MetricGroup.CpuMemory];
    private readonly HashSet<string> _picked = new(StringComparer.Ordinal);
    private HistoryCatalog _catalog = new(1, [], []);
    private IReadOnlyList<string> _charts = [];
    private HistoryRange _screen = HistoryRange.Between(null, null);

    /// <summary>Raised when a choice was made and planned.</summary>
    public event Action? Changed;

    /// <summary>Gets how the metrics are chosen.</summary>
    public HistoryExportSource Source { get; private set; }

    /// <summary>Gets the chosen groups.</summary>
    public IReadOnlySet<MetricGroup> Groups => _groups;

    /// <summary>Gets the metrics chosen one by one.</summary>
    public IReadOnlySet<string> Picked => _picked;

    /// <summary>Gets the period.</summary>
    public HistoryExportPeriod Period { get; private set; } = HistoryExportPeriod.OnScreen;

    /// <summary>Gets the bucket width, or 0 for every sample.</summary>
    public long StepMs { get; private set; }

    /// <summary>Gets a value indicating whether averages come with a true minimum.</summary>
    public bool Minimum { get; private set; }

    /// <summary>Gets the format.</summary>
    public HistoryFileFormat Format { get; private set; } = HistoryFileFormat.Excel;

    /// <summary>Gets the recorded dates, oldest first.</summary>
    public IReadOnlyList<DateOnly> Dates { get; private set; } = [];

    /// <summary>Gets the numbers of last days on offer.</summary>
    public IReadOnlyList<int> Lengths { get; private set; } = [];

    /// <summary>Gets the bucket widths on offer: those wider than the recording interval.</summary>
    public IReadOnlyList<long> Steps { get; private set; } = [];

    /// <summary>Gets how many recorded metrics each group has.</summary>
    public IReadOnlyDictionary<MetricGroup, int> GroupSizes { get; private set; } = new Dictionary<MetricGroup, int>();

    /// <summary>Gets what would be exported, or <see langword="null"/> while the choices do not make a request.</summary>
    public HistoryExportRequest? Request { get; private set; }

    /// <summary>Gets what that takes.</summary>
    public HistoryExportPlan? Plan { get; private set; }

    /// <summary>Gets why nothing can be exported.</summary>
    public Notice? Problem { get; private set; }

    /// <summary>Starts from what the page shows. Earlier choices stay as long as they still exist.</summary>
    /// <param name="catalog">What is recorded.</param>
    /// <param name="charts">The metrics on the charts.</param>
    /// <param name="screen">The range on screen.</param>
    public void Load(HistoryCatalog catalog, IReadOnlyList<string> charts, HistoryRange screen)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalog = catalog;
        _charts = charts;
        _screen = screen;
        if (_picked.Count == 0)
        {
            _picked.UnionWith(charts);
        }

        Dates = RecordedDates.Of(catalog, clock.LocalTimeZone);
        Lengths = HistoryExportPeriod.Offer(Dates, DateOnly.FromDateTime(clock.GetLocalNow().DateTime));
        Steps = [.. s_steps.Where(s => s > catalog.IntervalMs)];
        GroupSizes = Enum.GetValues<MetricGroup>().ToDictionary(static g => g, g => catalog.Metrics.Count(m => MetricGroups.Contains(g, m)));
        if (!EXISTS(Period))
        {
            Period = HistoryExportPeriod.OnScreen;
        }

        Refresh();
    }

    /// <summary>Chooses how to choose metrics.</summary>
    /// <param name="source">The way.</param>
    public void SetSource(HistoryExportSource source)
    {
        Source = source;
        Refresh();
    }

    /// <summary>Adds a group, or removes it.</summary>
    /// <param name="group">The group.</param>
    public void Toggle(MetricGroup group)
    {
        if (!_groups.Remove(group))
        {
            _ = _groups.Add(group);
        }

        Refresh();
    }

    /// <summary>Picks a metric, or removes it.</summary>
    /// <param name="path">The metric path.</param>
    public void Toggle(string path)
    {
        if (!_picked.Remove(path))
        {
            _ = _picked.Add(path);
        }

        Refresh();
    }

    /// <summary>Picks several metrics.</summary>
    /// <param name="paths">The metric paths.</param>
    public void Pick(IEnumerable<string> paths)
    {
        _picked.UnionWith(paths);
        Refresh();
    }

    /// <summary>Removes every picked metric.</summary>
    public void PickNone()
    {
        _picked.Clear();
        Refresh();
    }

    /// <summary>Chooses the period.</summary>
    /// <param name="period">The period.</param>
    public void SetPeriod(HistoryExportPeriod period)
    {
        Period = period;
        Refresh();
    }

    /// <summary>Chooses the detail.</summary>
    /// <param name="stepMs">The bucket width, or 0 for every sample.</param>
    public void SetStep(long stepMs)
    {
        StepMs = stepMs;
        Refresh();
    }

    /// <summary>Chooses whether averages come with a true minimum.</summary>
    /// <param name="minimum">Whether they do.</param>
    public void SetMinimum(bool minimum)
    {
        Minimum = minimum;
        Refresh();
    }

    /// <summary>Chooses the format.</summary>
    /// <param name="format">The format.</param>
    public void SetFormat(HistoryFileFormat format)
    {
        Format = format;
        Refresh();
    }

    /// <summary>Plans again: a range that ends now has moved on.</summary>
    public void Refresh()
    {
        PLAN();
        Changed?.Invoke();
    }

    private void PLAN()
    {
        Request = null;
        Plan = null;
        IReadOnlyList<string> metrics = METRICS();
        if (metrics.Count == 0)
        {
            Problem = new Notice(NoticeCode.ExportNoMetrics);
            return;
        }

        Problem = Period.Resolve(_catalog, _screen, clock.GetUtcNow().ToUnixTimeMilliseconds(), clock.LocalTimeZone, out long from, out long to);
        if (Problem is not null)
        {
            return;
        }

        Request = new HistoryExportRequest(metrics, from, to, StepMs, StepMs > 0 && Minimum, Format);
        Plan = HistoryExportPlan.Create(_catalog, Request, (long)clock.LocalTimeZone.GetUtcOffset(DateTimeOffset.FromUnixTimeMilliseconds(from)).TotalMilliseconds);
        Problem = Plan.Check(Format);
    }

    private bool EXISTS(HistoryExportPeriod period) => period == HistoryExportPeriod.OnScreen
        || (period.Days is { } days ? Lengths.Contains(days) : period is { First: { } first, Last: { } last } && Dates.Contains(first) && Dates.Contains(last));

    private IReadOnlyList<string> METRICS() => Source switch
    {
        HistoryExportSource.Groups => [.. _catalog.Metrics.Where(m => _groups.Any(g => MetricGroups.Contains(g, m)))],
        HistoryExportSource.Charts => [.. _charts.Where(_catalog.Metrics.Contains)],
        HistoryExportSource.Picked or _ => [.. _catalog.Metrics.Where(_picked.Contains)],
    };
}
