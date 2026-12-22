// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.Domain.Statistics;
using Nalix.Dashboard.Domain.Tests.TestSupport;

namespace Nalix.Dashboard.Domain.Tests.Statistics;

/// <summary>
/// Tests for <see cref="RecurrenceDetector"/>.
/// </summary>
public sealed class RecurrenceDetectorTests
{
    [Fact]
    public void Detect_OldTotal_IsNothing() => Assert.Empty(Find(300, static _ => 13_318));

    [Fact]
    public void Detect_SingleJump_IsInfo()
    {
        DiagnosticFinding finding = Assert.Single(Find(300, static i => i < 100 ? 0 : 500));
        Assert.Equal(FindingSeverity.Info, finding.Severity);
        Assert.Equal(NoticeCode.Occurred, finding.Message.Code);
    }

    [Theory]
    [InlineData(5, FindingSeverity.Warning)]
    [InlineData(1, FindingSeverity.Critical)]
    public void Detect_ThatKeepOccurring_IsAProblem(int everySeconds, FindingSeverity expected)
    {
        DiagnosticFinding finding = Assert.Single(Find(100, i => 7 + (Math.Max(0, i - 30) / everySeconds)));
        Assert.Equal(expected, finding.Severity);
        Assert.Equal(NoticeCode.Recurring, finding.Message.Code);
    }

    [Fact]
    public void Detect_Restart_IsNotAnError() => Assert.Empty(Find(100, static i => i < 50 ? 900 : 0));

    private static List<DiagnosticFinding> Find(int n, Func<int, double> value)
    {
        RecurrenceDetector detector = new(5, 60);
        return SeriesFixtures.Find((m, t, v, o) => detector.Detect(m, t, v, o), n, value);
    }
}
