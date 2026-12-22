// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Connection;
using Nalix.Dashboard.Application.Settings;
using Nalix.Dashboard.Domain.Connection;

namespace Nalix.Dashboard.Application.Tests.Connection;

/// <summary>
/// Tests for <see cref="ServerForm"/>.
/// </summary>
public sealed class ServerFormTests
{
    [Fact]
    public void UseTls_MovesOnlyAStandardPort()
    {
        ServerForm form = new() { UseTls = false };
        Assert.Equal(80, form.Port);
        form.UseTls = true;
        Assert.Equal(443, form.Port);

        form.Port = 57207;
        form.UseTls = false;
        Assert.Equal(57207, form.Port);
    }

    [Fact]
    public void Endpoint_TrimsAndFillsBlanks()
    {
        Assert.Equal("wss://example.com:65535/x", new ServerForm { Host = " example.com ", Port = 70_000, Path = " /x " }.Endpoint.ToString());
        Assert.Equal("wss://localhost:1/", new ServerForm { Host = " ", Port = 0, Path = string.Empty }.Endpoint.ToString());
    }

    [Fact]
    public void Key_IsRefusedOnlyAfterSubmitting()
    {
        ServerForm form = new() { Key = "abc" };
        Assert.False(form.IsKeyRefused, "still typing");
        form.Submit();
        Assert.True(form.IsKeyRefused, "submitted");
        form.Key = $" {new string('a', AccessKey.HexLength)} ";
        Assert.False(form.IsKeyRefused, "corrected");
    }

    [Fact]
    public void Fill_TakesTheServerOverAndDropsTheTypedKey()
    {
        ServerForm form = new() { Key = "abc" };
        form.Submit();
        form.Fill(SavedServer.Create(new ServerEndpoint { Host = "a", Port = 443, UseTls = false }, null) with { RememberKey = true });

        Assert.Equal("ws://a:443/ws/", form.Endpoint.ToString());
        Assert.True(form.RememberKey, "remembered");
        Assert.True(form.IsKeyBlank, "no key");
        Assert.False(form.IsKeyRefused, "a new start");

        form.Clear();
        Assert.Equal(string.Empty, form.Host);
        Assert.True(form.UseTls && form.Port == 443 && !form.RememberKey, "defaults");
    }
}
