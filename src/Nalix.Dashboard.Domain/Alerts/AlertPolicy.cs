// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Alerts;

/// <summary>
/// When something is worth a notification, and how often.
/// </summary>
/// <param name="LostAfter">How long a connection stays lost before it is announced, with the next attempt
/// to reconnect. Most come back within seconds.</param>
/// <param name="CoolDown">How long a metric must be quiet before it can be a new incident; also between two lost connections.</param>
/// <param name="AttentionEvery">The least time between two notifications about findings that call attention. One problem often
/// shows in several metrics, one after the other.</param>
/// <param name="AttentionPerHour">The most notifications in an hour that call attention, for findings and for the connection each.</param>
/// <param name="SettlingSamples">The samples after connecting, or after a gap, in which findings are not announced. Counters
/// jump over a gap, and a server that was just started is busy with itself.</param>
/// <param name="Gap">A pause between samples that counts as a gap: the browser or the computer slept.</param>
public sealed record AlertPolicy(
    TimeSpan LostAfter, TimeSpan CoolDown, TimeSpan AttentionEvery, int AttentionPerHour, int SettlingSamples, TimeSpan Gap)
{
    /// <summary>Gets the policy used by the dashboard.</summary>
    public static AlertPolicy Default { get; } = new(
        LostAfter: TimeSpan.FromSeconds(30),
        CoolDown: TimeSpan.FromMinutes(10),
        AttentionEvery: TimeSpan.FromMinutes(1),
        AttentionPerHour: 4,
        SettlingSamples: 30,
        Gap: TimeSpan.FromSeconds(90));
}
