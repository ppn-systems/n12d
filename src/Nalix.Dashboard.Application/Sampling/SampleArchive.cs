// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Settings;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Application.Sampling;

/// <summary>
/// What one server has sent so far: its latest report, the latest node of every section, and the metric history.
/// </summary>
internal sealed class SampleArchive
{
    private readonly Dictionary<string, ReportNode> _sections = new(StringComparer.Ordinal);

    /// <summary>Gets the per-metric history.</summary>
    public MetricHistory History { get; private set; } = new(new DashboardSettings().HistorySize);

    /// <summary>Gets the most recent snapshot.</summary>
    public ObservationSnapshot? Latest { get; private set; }

    /// <summary>Gets the latest node of a section, even if the most recent sample did not have it.</summary>
    /// <param name="key">The section key.</param>
    /// <returns>The node, or <see langword="null"/> when never received.</returns>
    public ReportNode? Section(string key) => _sections.GetValueOrDefault(key);

    /// <summary>Keeps a sample.</summary>
    /// <param name="snapshot">The sample.</param>
    /// <param name="intervalMs">The time between samples.</param>
    public void Add(ObservationSnapshot snapshot, double intervalMs)
    {
        Latest = snapshot;
        foreach (ReportNode section in snapshot.Root.Children)
        {
            _sections[section.Name] = section;
        }

        History.Record(snapshot, intervalMs);
    }

    /// <summary>Drops everything, for a server that has sent nothing yet.</summary>
    /// <param name="settings">Tells how long the new history is and which metrics it must keep.</param>
    public void Reset(DashboardSettings settings)
    {
        Latest = null;
        _sections.Clear();
        History = new MetricHistory(settings.HistorySize);
        History.Require(LimitNeeds.Metrics(settings.Rules));
    }

    /// <summary>Drops the history only. The new one goes on following the same metrics.</summary>
    public void ClearHistory() => History = new MetricHistory(History.Capacity, History);

    /// <summary>Applies changed preferences. Another history size starts the history anew.</summary>
    /// <param name="settings">The preferences.</param>
    public void Apply(DashboardSettings settings)
    {
        if (settings.HistorySize != History.Capacity)
        {
            History = new MetricHistory(settings.HistorySize, History);
        }

        History.Require(LimitNeeds.Metrics(settings.Rules));
    }
}
