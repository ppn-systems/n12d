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

    /// <summary>How long a finding counts after it was last seen, in milliseconds. The verdict is about now.</summary>
    public const long RecentMs = 120_000;

    /// <summary>Tells whether a finding still says something about the present.</summary>
    /// <param name="finding">The finding.</param>
    /// <param name="now">The time of the latest sample, Unix milliseconds.</param>
    /// <returns><see langword="true"/> when it was seen within <see cref="RecentMs"/> and does not say it has ended.</returns>
    public static bool IsRecent(DiagnosticFinding finding, long now)
    {
        ArgumentNullException.ThrowIfNull(finding);
        return !finding.HasEnded && finding.At >= now - RecentMs;
    }

    /// <summary>
    /// Judges the server from its recent findings: the worst severity decides.
    /// </summary>
    /// <param name="findings">The findings.</param>
    /// <param name="samples">The number of samples analysed.</param>
    /// <param name="now">The time of the latest sample, Unix milliseconds; when omitted every finding counts.</param>
    /// <returns>The verdict.</returns>
    public static HealthVerdict From(IReadOnlyCollection<DiagnosticFinding> findings, long samples, long now = 0)
    {
        ArgumentNullException.ThrowIfNull(findings);
        if (samples < MinimumSamples)
        {
            return new HealthVerdict(HealthLevel.Unknown, 0);
        }

        int critical = findings.Count(f => f.Severity == FindingSeverity.Critical && IsRecent(f, now));
        if (critical > 0)
        {
            return new HealthVerdict(HealthLevel.Critical, critical);
        }

        int warnings = findings.Count(f => f.Severity == FindingSeverity.Warning && IsRecent(f, now));
        return new HealthVerdict(warnings > 0 ? HealthLevel.Attention : HealthLevel.Healthy, warnings);
    }
}
