// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;

namespace Nalix.Dashboard.Domain.Tests.TestSupport;

/// <summary>
/// Time series builders and the call every detector shares.
/// </summary>
internal static class SeriesFixtures
{
    /// <summary>The time of the first sample.</summary>
    public const long Start = 1_700_000_000_000L;

    /// <summary>
    /// Runs a detector over <paramref name="n"/> samples, by default one second apart.
    /// </summary>
    public static List<DiagnosticFinding> Find(
        Action<string, long[], double[], List<DiagnosticFinding>> detect, int n, Func<int, double> value, string metric = "Test.Metric", long stepMs = 1000)
    {
        List<DiagnosticFinding> findings = [];
        detect(metric, [.. Enumerable.Range(0, n).Select(i => Start + (i * stepMs))], [.. Enumerable.Range(0, n).Select(value)], findings);
        return findings;
    }

    /// <summary>The time of a sample taken every second.</summary>
    public static long At(int index) => Start + (index * 1000L);
}
