// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Application.Ports;

/// <summary>
/// Whether the browser lets the dashboard show notifications.
/// </summary>
public enum NotificationAccess : byte
{
    /// <summary>This browser, or this page, has no notifications.</summary>
    Unsupported,

    /// <summary>An iPhone or iPad, which has them only in the installed app.</summary>
    NeedsInstall,

    /// <summary>The user has not been asked.</summary>
    NotAsked,

    /// <summary>The user or the browser said no. Only the browser's own settings can undo it.</summary>
    Blocked,

    /// <summary>Allowed.</summary>
    Granted
}

/// <summary>
/// A notification, in words.
/// </summary>
/// <param name="Tag">Names the subject: a new notification replaces the one with the same tag.</param>
/// <param name="Title">The first line.</param>
/// <param name="Body">The text.</param>
/// <param name="Page">The page a click opens, relative to the app.</param>
/// <param name="Silent">Whether to replace without sound or vibration.</param>
public sealed record NotificationText(string Tag, string Title, string Body, string Page, bool Silent);

/// <summary>
/// The browser's own notifications, and what decides when they are needed. No push service is involved, so nothing arrives once
/// the dashboard is closed.
/// </summary>
public interface INotificationCenter
{
    /// <summary>Raised when <see cref="Access"/> or <see cref="IsHidden"/> changes.</summary>
    event Action? Changed;

    /// <summary>Gets whether notifications can be shown.</summary>
    NotificationAccess Access { get; }

    /// <summary>Gets a value indicating whether the user cannot see the dashboard: another tab, a minimized window.</summary>
    bool IsHidden { get; }

    /// <summary>Starts following the browser. Safe to call more than once.</summary>
    /// <returns>A task completing when <see cref="Access"/> and <see cref="IsHidden"/> are known.</returns>
    ValueTask StartAsync();

    /// <summary>Asks the user for permission. Call it directly from a click, or the browser ignores it.</summary>
    /// <returns>The answer.</returns>
    ValueTask<NotificationAccess> RequestAsync();

    /// <summary>Shows a notification, or replaces the one with the same tag. All are removed once the dashboard is visible.</summary>
    /// <param name="text">The notification.</param>
    /// <returns>A task completing when handed to the browser.</returns>
    ValueTask ShowAsync(NotificationText text);
}
