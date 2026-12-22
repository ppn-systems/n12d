// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Alerts;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Application.Settings;
using Nalix.Dashboard.Controls.Localization;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.Pages.Layout;
using Nalix.Dashboard.Pages.Shared;
using PageTexts = Nalix.Dashboard.Pages.Resources.Language;

namespace Nalix.Dashboard.Pages.Tests;

/// <summary>
/// Tests for AlertText.
/// </summary>
public sealed class AlertTextTests
{
    private static readonly SavedServer s_server = SavedServer.Create(new ServerEndpoint { Host = "game.example" });

    [Fact]
    public void AFinding_OpensItsMetric()
    {
        NotificationText text = Write("en", new FindingsAlert(s_server, false, [Finding("Process.CpuPercent")]));
        Assert.Equal("Critical: CPU", text.Title);
        Assert.Equal("why\ngame.example", text.Body);
        Assert.Equal("metric?p=Process.CpuPercent", text.Page);
        Assert.Equal("Nghiêm trọng: CPU", Write("vi", new FindingsAlert(s_server, false, [Finding("Process.CpuPercent")])).Title);
    }

    [Fact]
    public void SeveralFindings_OpenTheDiagnostics()
    {
        NotificationText text = Write("en", new FindingsAlert(s_server, true, [Finding("Process.CpuPercent"), Finding("Dashboard.RoundTripMs")]));
        Assert.Equal("2 critical findings", text.Title);
        Assert.StartsWith("CPU, ", text.Body, StringComparison.Ordinal);
        Assert.NotNull(NavModel.Resolve(text.Page));
        Assert.True(text.Silent, "silent");
    }

    [Fact]
    public void TheConnection_ReplacesItsOwnNotification()
    {
        NotificationText lost = Write("en", new ConnectionLostAlert(s_server, false, TimeSpan.FromSeconds(30.4)));
        NotificationText back = Write("en", new ConnectionRestoredAlert(s_server, TimeSpan.FromMinutes(2)));
        Assert.Equal("No answer from game.example for 30 s. The dashboard keeps trying to reconnect.", lost.Body);
        Assert.Equal("game.example is back after 2m 0s.", back.Body);
        Assert.Equal(lost.Tag, back.Tag);
        Assert.NotNull(NavModel.Resolve(lost.Page));
    }

    [Fact]
    public void ANamedServer_IsCalledByItsName()
    {
        NotificationText text = Write("en", new ConnectionLostAlert(s_server.WithName("Lobby"), false, TimeSpan.FromSeconds(30)));
        Assert.StartsWith("No answer from Lobby", text.Body, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryAccessState_HasAText()
    {
        ResxStringLocalizer<PageTexts> texts = new(new UiLanguage());
        Assert.All(Enum.GetNames<NotificationAccess>(), name => Assert.False(texts["Alerts_" + name].ResourceNotFound, name));
    }

    private static NotificationText Write(string code, Alert alert)
    {
        UiLanguage language = new();
        _ = language.Set(code);
        return AlertText.Of(alert, new ResxStringLocalizer<PageTexts>(language), new FieldNames(language));
    }

    private static DiagnosticFinding Finding(string metric)
        => new(FindingKind.Spike, FindingSeverity.Critical, metric, new Notice(NoticeCode.Raw, "why"), 9, 1);
}
