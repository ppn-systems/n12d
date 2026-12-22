// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Ports;

namespace Nalix.Dashboard.Application.Tests.TestSupport;

/// <summary>
/// A browser whose permission and visibility the test decides.
/// </summary>
internal sealed class FakeNotificationCenter : INotificationCenter
{
    public event Action? Changed;

    public NotificationAccess Access { get; private set; } = NotificationAccess.Granted;

    public bool IsHidden { get; private set; }

    public void Set(bool hidden, NotificationAccess access = NotificationAccess.Granted)
    {
        IsHidden = hidden;
        Access = access;
        Changed?.Invoke();
    }

    public ValueTask StartAsync() => ValueTask.CompletedTask;

    public ValueTask<NotificationAccess> RequestAsync() => ValueTask.FromResult(Access);

    public ValueTask ShowAsync(NotificationText text) => ValueTask.CompletedTask;
}
