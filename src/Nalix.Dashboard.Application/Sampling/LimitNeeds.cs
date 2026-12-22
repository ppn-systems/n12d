// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Application.Sampling;

/// <summary>
/// What has to be sampled and kept so that the user's limits can be checked, whichever view is open.
/// </summary>
internal static class LimitNeeds
{
    /// <summary>Gets the sections with a limit.</summary>
    /// <param name="rules">The limits; those switched off need nothing.</param>
    /// <returns>The sections.</returns>
    public static RuntimeObservationTargets Targets(IReadOnlyList<MetricRule> rules)
    {
        RuntimeObservationTargets targets = RuntimeObservationTargets.NONE;
        foreach (MetricRule rule in rules)
        {
            if (rule.Enabled && Sections.FindByMetric(rule.Metric) is { } section)
            {
                targets |= section.Target;
            }
        }

        return targets;
    }

    /// <summary>Gets the metrics with a limit, which are kept even if their list is too long to be kept in full.</summary>
    /// <param name="rules">The limits; those switched off need nothing.</param>
    /// <returns>The metric paths.</returns>
    public static IEnumerable<string> Metrics(IReadOnlyList<MetricRule> rules)
        => rules.Where(static rule => rule.Enabled).Select(static rule => rule.Metric);
}
