// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Alerts;

/// <summary>
/// What is new about the connection.
/// </summary>
public enum LossNews : byte
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>It is lost and did not come back by itself.</summary>
    Lost,

    /// <summary>A loss that was told is over.</summary>
    Restored
}

/// <summary>
/// Decides when a lost connection is news: once, after it stayed lost for a while and nobody saw it.
/// </summary>
/// <param name="lostAfter">How long it must stay lost.</param>
public sealed class LossTracker(TimeSpan lostAfter)
{
    private DateTimeOffset? _since;
    private bool _settled;
    private bool _told;

    /// <summary>Gets how long the connection has been lost, or was when it came back.</summary>
    public TimeSpan Lasted { get; private set; }

    /// <summary>Takes note of the connection.</summary>
    /// <param name="isLost">Whether it is lost and being reopened; <see langword="false"/> also when the user closed it.</param>
    /// <param name="isOpen">Whether it is open.</param>
    /// <param name="isWatched">Whether the user is looking, and so needs no telling.</param>
    /// <param name="now">The current time.</param>
    /// <returns>What to tell.</returns>
    public LossNews Observe(bool isLost, bool isOpen, bool isWatched, DateTimeOffset now)
    {
        if (isLost)
        {
            _since ??= now;
            Lasted = now - _since.Value;
            if (_settled || isWatched || Lasted < lostAfter)
            {
                return LossNews.None;
            }

            _settled = true;
            _told = true;
            return LossNews.Lost;
        }

        if (_since is not { } since)
        {
            return LossNews.None;
        }

        Lasted = now - since;
        bool restored = _told && isOpen && !isWatched;
        Reset();
        return restored ? LossNews.Restored : LossNews.None;
    }

    /// <summary>
    /// Notes that no notification about the loss is shown, because the user looked at the dashboard or it was one too many.
    /// </summary>
    /// <param name="now">The current time.</param>
    public void Dismiss(DateTimeOffset now)
    {
        // The dashboard's banner told whoever was looking; the same loss is not news once they leave.
        _settled |= now - _since >= lostAfter;
        _told = false;
    }

    /// <summary>Forgets the loss.</summary>
    public void Reset()
    {
        _since = null;
        _settled = false;
        _told = false;
    }
}
