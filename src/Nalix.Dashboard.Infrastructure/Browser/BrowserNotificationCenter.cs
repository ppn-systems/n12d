// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.JSInterop;
using Nalix.Dashboard.Application.Ports;

namespace Nalix.Dashboard.Infrastructure.Browser;

/// <summary>
/// <see cref="INotificationCenter"/> over the browser's notifications and page visibility (<c>wwwroot/js/notifications.js</c>).
/// </summary>
public sealed class BrowserNotificationCenter(IJSRuntime js) : INotificationCenter, IDisposable
{
    private DotNetObjectReference<BrowserNotificationCenter>? _self;

    /// <inheritdoc/>
    public event Action? Changed;

    /// <inheritdoc/>
    public NotificationAccess Access { get; private set; }

    /// <inheritdoc/>
    public bool IsHidden { get; private set; }

    /// <inheritdoc/>
    public async ValueTask StartAsync()
    {
        if (_self is null)
        {
            _self = DotNetObjectReference.Create(this);
            await js.InvokeVoidAsync("n12dNotifications.watch", _self);
        }
    }

    /// <inheritdoc/>
    public async ValueTask<NotificationAccess> RequestAsync()
    {
        Report(await js.InvokeAsync<string>("n12dNotifications.request"), IsHidden);
        return Access;
    }

    /// <inheritdoc/>
    public ValueTask ShowAsync(NotificationText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return js.InvokeVoidAsync("n12dNotifications.show", text.Tag, text.Title, text.Body, text.Page, text.Silent);
    }

    /// <summary>Called by the script when the permission or the visibility changes.</summary>
    /// <param name="access"><c>granted</c>, <c>denied</c>, <c>default</c>, <c>install</c> or <c>unsupported</c>.</param>
    /// <param name="hidden">Whether the page is hidden.</param>
    [JSInvokable]
    public void Report(string access, bool hidden)
    {
        NotificationAccess parsed = access switch
        {
            "granted" => NotificationAccess.Granted,
            "denied" => NotificationAccess.Blocked,
            "default" => NotificationAccess.NotAsked,
            "install" => NotificationAccess.NeedsInstall,
            _ => NotificationAccess.Unsupported,
        };
        if (parsed != Access || hidden != IsHidden)
        {
            Access = parsed;
            IsHidden = hidden;
            Changed?.Invoke();
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _self?.Dispose();
}
