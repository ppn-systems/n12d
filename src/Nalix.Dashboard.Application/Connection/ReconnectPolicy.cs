// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Application.Connection;

/// <summary>
/// Decides when a connection counts as lost and how long to wait before each reconnect attempt.
/// </summary>
/// <param name="FailureThreshold">Consecutive failed samples that count as a lost connection.</param>
/// <param name="FirstDelay">The delay before the first attempt; doubles on each further attempt.</param>
/// <param name="MaxDelay">The longest delay.</param>
public sealed record ReconnectPolicy(int FailureThreshold, TimeSpan FirstDelay, TimeSpan MaxDelay)
{
    /// <summary>Gets the policy used by the dashboard: three failures, then 1 s doubling up to 30 s.</summary>
    public static ReconnectPolicy Default { get; } = new(3, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30));

    /// <summary>Gets the delay before an attempt.</summary>
    /// <param name="attempt">The zero-based attempt number.</param>
    /// <returns>The delay.</returns>
    public TimeSpan DelayBefore(int attempt)
    {
        double ms = FirstDelay.TotalMilliseconds * Math.Pow(2, Math.Clamp(attempt, 0, 30));
        return ms >= MaxDelay.TotalMilliseconds ? MaxDelay : TimeSpan.FromMilliseconds(ms);
    }

    /// <summary>Gets whether this many consecutive failures count as a lost connection.</summary>
    /// <param name="consecutiveFailures">The failures in a row.</param>
    /// <returns><see langword="true"/> when the connection should be reopened.</returns>
    public bool IsLost(int consecutiveFailures) => consecutiveFailures >= FailureThreshold;
}
