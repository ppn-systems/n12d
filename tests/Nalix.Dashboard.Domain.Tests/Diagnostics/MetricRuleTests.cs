// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Domain.Tests.Diagnostics;

/// <summary>
/// Tests for MetricRule.
/// </summary>
public sealed class MetricRuleTests
{
    private static readonly MetricRule s_rule = new("Process.CpuPercent", RuleDirection.Above, 80);

    [Fact]
    public void Clean_DropsWhatCannotBeEvaluated()
    {
        MetricRule?[] rules =
        [
            s_rule,
            null,
            s_rule with { },
            s_rule with { Metric = " " },
            s_rule with { Metric = null! },
            s_rule with { Metric = new string('a', 300) },
            s_rule with { Limit = double.NaN },
            s_rule with { Limit = double.PositiveInfinity },
            s_rule with { HoldSeconds = -1 },
            s_rule with { HoldSeconds = MetricRule.MaxHoldSeconds + 1 },
            s_rule with { Severity = FindingSeverity.Info },
            s_rule with { Severity = (FindingSeverity)9 },
            s_rule with { Direction = (RuleDirection)9 },
            s_rule with { Limit = 90, Enabled = false },
        ];

        Assert.Equal([s_rule, s_rule with { Limit = 90, Enabled = false }], MetricRule.Clean(rules));
        Assert.Empty(MetricRule.Clean(null));
    }

    [Fact]
    public void Clean_KeepsTheFirstRulesUpToTheMost()
    {
        IReadOnlyList<MetricRule> rules = MetricRule.Clean(Enumerable.Range(0, 100).Select(static i => s_rule with { Limit = i }));
        Assert.Equal(MetricRule.MaxRules, rules.Count);
        Assert.Equal(0, rules[0].Limit);
    }

    [Fact]
    public void Suggestions_AreUsable() => Assert.Equal(MetricRule.Suggestions, MetricRule.Clean(MetricRule.Suggestions));

    [Fact]
    public void FindByMetric_ReadsTheFirstSegment()
    {
        Assert.Same(Sections.Tasks, Sections.FindByMetric("Tasks.Process.Threads"));
        Assert.Same(Sections.Buffers, Sections.FindByMetric("Buffers[4096].Rented"));
        Assert.Null(Sections.FindByMetric("Dashboard.RoundTripMs"));
        Assert.Null(Sections.FindByMetric(null));
    }
}
