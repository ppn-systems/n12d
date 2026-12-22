// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Diagnostics;

/// <summary>
/// The overall state of the observed server.
/// </summary>
public enum HealthLevel : byte
{
    /// <summary>Not enough samples to judge.</summary>
    Unknown,

    /// <summary>No finding that needs attention.</summary>
    Healthy,

    /// <summary>At least one warning.</summary>
    Attention,

    /// <summary>At least one critical finding.</summary>
    Critical
}

/// <summary>
/// The verdict drawn from the current findings.
/// </summary>
/// <param name="Level">The overall state.</param>
/// <param name="Findings">How many findings support that level.</param>
public readonly record struct HealthVerdict(HealthLevel Level, int Findings)
{
    /// <summary>The number of samples needed before a verdict means anything.</summary>
    public const int MinimumSamples = 5;

    /// <summary>
    /// Judges the server from its findings: the worst severity decides.
    /// </summary>
    /// <param name="findings">The current findings.</param>
    /// <param name="samples">The number of samples analysed.</param>
    /// <returns>The verdict.</returns>
    public static HealthVerdict From(IReadOnlyCollection<DiagnosticFinding> findings, long samples)
    {
        ArgumentNullException.ThrowIfNull(findings);
        if (samples < MinimumSamples)
        {
            return new HealthVerdict(HealthLevel.Unknown, 0);
        }

        int critical = findings.Count(static f => f.Severity == FindingSeverity.Critical);
        if (critical > 0)
        {
            return new HealthVerdict(HealthLevel.Critical, critical);
        }

        int warnings = findings.Count(static f => f.Severity == FindingSeverity.Warning);
        return new HealthVerdict(warnings > 0 ? HealthLevel.Attention : HealthLevel.Healthy, warnings);
    }
}
