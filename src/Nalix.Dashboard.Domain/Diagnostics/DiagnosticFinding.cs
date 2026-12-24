// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Domain.Diagnostics;

/// <summary>
/// The kind of anomaly a detector reports.
/// </summary>
public enum FindingKind : byte
{
    /// <summary>A value far above what is usual: a burst, a limit exceeded, or errors that occurred.</summary>
    Spike,

    /// <summary>A steady climb, such as a memory or handle leak.</summary>
    Trend,

    /// <summary>A limit set by the user (<see cref="MetricRule"/>) that is, or a short while ago was, breached.</summary>
    Limit
}

/// <summary>
/// How urgent a finding is.
/// </summary>
public enum FindingSeverity : byte
{
    /// <summary>Worth knowing, but no problem by itself.</summary>
    Info,

    /// <summary>Likely a problem.</summary>
    Warning,

    /// <summary>Almost certainly a problem.</summary>
    Critical
}

/// <summary>
/// One anomaly detected in a metric series.
/// </summary>
/// <param name="Kind">The anomaly kind.</param>
/// <param name="Severity">The urgency.</param>
/// <param name="Metric">The metric path, e.g. <c>Process.WorkingSetBytes</c>.</param>
/// <param name="Message">What was seen.</param>
/// <param name="Score">The value for spikes, growth per minute for trends, distance past the limit for limits.</param>
/// <param name="At">The Unix-millisecond time it was last seen: the latest sample while it goes on.</param>
public sealed record DiagnosticFinding(FindingKind Kind, FindingSeverity Severity, string Metric, Notice Message, double Score, long At)
{
    /// <summary>
    /// Gets the Unix-millisecond time it began, as far as the kept samples show. It is not an identity: it moves on once the
    /// start of a long incident has left the history, and for a trend it is the start of the minutes looked at, which move
    /// with every sample.
    /// </summary>
    public long Since { get; init; } = At;

    /// <summary>Gets a value indicating whether it says itself that it has ended, as a breach of a user's limit does.</summary>
    public bool HasEnded => Message.Code is NoticeCode.WasAboveLimit or NoticeCode.WasBelowLimit
        or NoticeCode.WasAboveLimitOnAndOff or NoticeCode.WasBelowLimitOnAndOff;
}
