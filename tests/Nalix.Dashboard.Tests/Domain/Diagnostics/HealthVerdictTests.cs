// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Tests.TestSupport;

namespace Nalix.Dashboard.Tests.Domain.Diagnostics;

/// <summary>
/// Tests for HealthVerdict.
/// </summary>
public sealed class HealthVerdictTests
{
    [Test]
    public void From_WorstSeverityDecides()
    {
        DiagnosticFinding warning = new(FindingKind.Spike, FindingSeverity.Warning, "a", "m", 1, 1);
        DiagnosticFinding critical = warning with { Severity = FindingSeverity.Critical };
        DiagnosticFinding info = warning with { Severity = FindingSeverity.Info };

        Check.Equal(new HealthVerdict(HealthLevel.Healthy, 0), HealthVerdict.From([info], 100));
        Check.Equal(new HealthVerdict(HealthLevel.Attention, 2), HealthVerdict.From([warning, info, warning], 100));
        Check.Equal(new HealthVerdict(HealthLevel.Critical, 1), HealthVerdict.From([warning, critical], 100));
    }

    [Test]
    public void From_TooFewSamples_IsUnknown()
        => Check.Equal(HealthLevel.Unknown, HealthVerdict.From([], HealthVerdict.MinimumSamples - 1).Level);
}
