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

    // The list draws one row per identity, so two would break the page, also after a reload.
    [Fact]
    public void Clean_ARuleOnAndOff_IsOneRule()
    {
        MetricRule off = s_rule with { Enabled = false };
        Assert.Equal([off], MetricRule.Clean([off, s_rule, off]));
        Assert.Equal([s_rule], MetricRule.Clean([s_rule, off]));
    }

    [Fact]
    public void Put_ALimitThatIsSwitchedOff_SwitchesItOnInItsPlace()
    {
        MetricRule off = s_rule with { Enabled = false };
        MetricRule other = s_rule with { Limit = 95 };
        Assert.Equal([s_rule, other], MetricRule.Put([off, other], s_rule));
        Assert.Equal([other, s_rule], MetricRule.Put([other], s_rule));
    }

    [Fact]
    public void Put_AnEditThatEndsInACopy_LeavesTheEditedRule()
    {
        MetricRule off = s_rule with { Enabled = false };
        MetricRule edited = s_rule with { Limit = 95 };
        MetricRule last = s_rule with { Limit = 99 };
        Assert.Equal([s_rule, last], MetricRule.Put([off, edited, last], s_rule, replaced: edited));
        Assert.Equal([s_rule, last], MetricRule.Put([edited, off, last], s_rule, replaced: edited));
    }

    [Fact]
    public void Put_ReplacesOnlyTheEditedRule()
    {
        MetricRule edited = s_rule with { Limit = 95 };
        Assert.Equal([s_rule, edited with { Limit = 90 }], MetricRule.Put([s_rule, edited], edited with { Limit = 90 }, replaced: edited));
        Assert.Equal([s_rule, edited with { Enabled = false }], MetricRule.Put([s_rule, edited], edited with { Enabled = false }, replaced: edited));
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
