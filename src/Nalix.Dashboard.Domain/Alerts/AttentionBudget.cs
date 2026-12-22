// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Alerts;

/// <summary>
/// How a notification may appear.
/// </summary>
public enum Attention : byte
{
    /// <summary>With a sound and a banner.</summary>
    Loud,

    /// <summary>Only by updating the notification that is shown already.</summary>
    Silent,

    /// <summary>Not at all: there were enough.</summary>
    None
}

/// <summary>
/// Limits how often the user is disturbed, however much there is to tell.
/// </summary>
/// <param name="every">The least time between two loud notifications; what comes sooner is silent.</param>
/// <param name="perHour">The most loud notifications in an hour; after that nothing appears.</param>
public sealed class AttentionBudget(TimeSpan every, int perHour)
{
    private readonly Queue<DateTimeOffset> _spent = [];
    private DateTimeOffset? _last;

    /// <summary>Asks how a notification may appear now, and counts it.</summary>
    /// <param name="now">The current time.</param>
    /// <returns>How it may appear.</returns>
    public Attention Ask(DateTimeOffset now)
    {
        if (now - _last < every)
        {
            return Attention.Silent;
        }

        while (_spent.TryPeek(out DateTimeOffset oldest) && now - oldest >= TimeSpan.FromHours(1))
        {
            _ = _spent.Dequeue();
        }

        if (_spent.Count >= perHour)
        {
            return Attention.None;
        }

        _spent.Enqueue(now);
        _last = now;
        return Attention.Loud;
    }

    /// <summary>Lets the next notification be loud again, as there is none left to update. The hour still counts.</summary>
    public void StartOver() => _last = null;
}
