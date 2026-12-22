// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.JSInterop;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Infrastructure.Browser;

namespace Nalix.Dashboard.Infrastructure.Tests.Browser;

/// <summary>
/// Tests for BrowserNotificationCenter.
/// </summary>
public sealed class BrowserNotificationCenterTests
{
    [Theory]
    [InlineData("granted", NotificationAccess.Granted)]
    [InlineData("denied", NotificationAccess.Blocked)]
    [InlineData("default", NotificationAccess.NotAsked)]
    [InlineData("install", NotificationAccess.NeedsInstall)]
    [InlineData("anything else", NotificationAccess.Unsupported)]
    public async Task Request_ReturnsTheAnswer(string answer, NotificationAccess expected)
    {
        using BrowserNotificationCenter center = new(new Script(answer));
        Assert.Equal(expected, await center.RequestAsync());
        Assert.Equal(expected, center.Access);
    }

    [Fact]
    public void Report_TellsOnlyWhatChanged()
    {
        using BrowserNotificationCenter center = new(new Script("granted"));
        int changes = 0;
        center.Changed += () => changes++;
        center.Report("granted", hidden: true);
        center.Report("granted", hidden: true);
        Assert.True(center.IsHidden, "hidden");
        center.Report("granted", hidden: false);
        Assert.Equal(2, changes);
    }

    private sealed class Script(string answer) : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult((TValue)(object)answer);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);
    }
}
