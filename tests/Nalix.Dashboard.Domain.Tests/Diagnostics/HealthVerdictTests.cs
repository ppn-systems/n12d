// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Domain.Tests.Diagnostics;

/// <summary>
/// Tests for HealthVerdict.
/// </summary>
public sealed class HealthVerdictTests
{
    [Fact]
    public void From_WorstSeverityDecides()
    {
        DiagnosticFinding warning = new(FindingKind.Spike, FindingSeverity.Warning, "a", new Notice(NoticeCode.Raw, "m"), 1, 1);
        DiagnosticFinding critical = warning with { Severity = FindingSeverity.Critical };
        DiagnosticFinding info = warning with { Severity = FindingSeverity.Info };

        Assert.Equal(new HealthVerdict(HealthLevel.Healthy, 0), HealthVerdict.From([info], 100));
        Assert.Equal(new HealthVerdict(HealthLevel.Attention, 2), HealthVerdict.From([warning, info, warning], 100));
        Assert.Equal(new HealthVerdict(HealthLevel.Critical, 1), HealthVerdict.From([warning, critical], 100));
    }

    [Fact]
    public void From_TooFewSamples_IsUnknown()
        => Assert.Equal(HealthLevel.Unknown, HealthVerdict.From([], HealthVerdict.MinimumSamples - 1).Level);

    [Theory]
    [InlineData(NoticeCode.AboveLimit, HealthLevel.Critical)]
    [InlineData(NoticeCode.WasAboveLimit, HealthLevel.Healthy)]
    [InlineData(NoticeCode.WasBelowLimit, HealthLevel.Healthy)]
    public void From_ALimitOfTheUser_CountsWhileItIsBreached(NoticeCode code, HealthLevel expected)
    {
        DiagnosticFinding breach = new(FindingKind.Limit, FindingSeverity.Critical, "a", new Notice(code), 1, 1_000);
        Assert.Equal(expected, HealthVerdict.From([breach], 100, 1_000).Level);
    }

    [Fact]
    public void From_ThePast_DoesNotCount()
    {
        DiagnosticFinding old = new(FindingKind.Spike, FindingSeverity.Critical, "a", new Notice(NoticeCode.Raw, "m"), 1, 1_000);
        Assert.Equal(HealthLevel.Critical, HealthVerdict.From([old], 100, 1_000 + HealthVerdict.RecentMs).Level);
        Assert.Equal(HealthLevel.Healthy, HealthVerdict.From([old], 100, 1_001 + HealthVerdict.RecentMs).Level);
    }
}
