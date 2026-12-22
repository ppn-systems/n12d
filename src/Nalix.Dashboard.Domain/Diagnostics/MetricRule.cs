// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Metrics;

namespace Nalix.Dashboard.Domain.Diagnostics;

/// <summary>
/// The side of a limit that is a breach.
/// </summary>
public enum RuleDirection : byte
{
    /// <summary>Values greater than the limit.</summary>
    Above,

    /// <summary>Values less than the limit.</summary>
    Below
}

/// <summary>
/// A limit the user set for one metric. Two rules with the same values are the same rule.
/// </summary>
/// <param name="Metric">The metric path, e.g. <c>Process.WorkingSetBytes</c>.</param>
/// <param name="Direction">The side of the limit that is a breach. The limit itself is not.</param>
/// <param name="Limit">The limit, in the metric's own unit.</param>
/// <param name="HoldSeconds">How long the breach must last before it is reported.</param>
/// <param name="Severity">How urgent a breach is: a warning or critical.</param>
/// <param name="Enabled">Whether the rule is evaluated.</param>
public sealed record MetricRule(
    string Metric,
    RuleDirection Direction,
    double Limit,
    int HoldSeconds = MetricRule.DefaultHoldSeconds,
    FindingSeverity Severity = FindingSeverity.Warning,
    bool Enabled = true)
{
    /// <summary>How long a breach must last unless the user says otherwise.</summary>
    public const int DefaultHoldSeconds = 30;

    /// <summary>The longest hold. Even the smallest history kept covers it at the slowest sampling interval.</summary>
    public const int MaxHoldSeconds = 600;

    /// <summary>The most rules kept, so that evaluating them stays cheap.</summary>
    public const int MaxRules = 20;

    private const int MaxMetricLength = 256;

    /// <summary>Gets rules that make sense for most servers. None is active until the user adds it.</summary>
    public static IReadOnlyList<MetricRule> Suggestions { get; } =
    [
        new(MetricPaths.CpuPercent, RuleDirection.Above, 80),
        new("Process.WorkingSetBytes", RuleDirection.Above, 1024d * 1024 * 1024, 60),
        new("Process.ThreadPoolPendingItems", RuleDirection.Above, 100),
        new(MetricPaths.RoundTripMs, RuleDirection.Above, 500),
    ];

    /// <summary>Gets a value indicating whether the rule can be evaluated.</summary>
    public bool IsValid
        => !string.IsNullOrWhiteSpace(Metric)
        && Metric.Length <= MaxMetricLength
        && double.IsFinite(Limit)
        && HoldSeconds is >= 0 and <= MaxHoldSeconds
        && Direction is (RuleDirection.Above or RuleDirection.Below)
        && Severity is (FindingSeverity.Warning or FindingSeverity.Critical);

    /// <summary>
    /// Keeps the rules that can be evaluated: valid, each once, at most <see cref="MaxRules"/>.
    /// </summary>
    /// <param name="rules">Rules from outside, or <see langword="null"/>.</param>
    /// <returns>The usable rules in their order.</returns>
    public static IReadOnlyList<MetricRule> Clean(IEnumerable<MetricRule?>? rules)
        => rules is null ? [] : [.. rules.OfType<MetricRule>().Where(static r => r.IsValid).Distinct().Take(MaxRules)];

    /// <summary>Tells whether a value is on the wrong side of the limit.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="false"/> for a value at the limit, and for NaN.</returns>
    public bool IsBreachedBy(double value) => Direction == RuleDirection.Above ? value > Limit : value < Limit;
}
