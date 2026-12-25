// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using Nalix.Dashboard.Application;
using Nalix.Dashboard.Application.Diagnostics;
using Nalix.Dashboard.Application.Tests.TestSupport;
using Nalix.Dashboard.Controls;
using Nalix.Dashboard.Controls.Localization;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Pages.Pages;
using Nalix.Dashboard.Pages.Shared;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Pages.Tests;

/// <summary>
/// Renders pages to HTML after the server stopped reporting a number they show.
/// </summary>
public sealed class StaleFiguresTests
{
    private const string Stores = "Sessions.TotalStoresAttempted";

    private readonly FakeServer _server = new();
    private readonly DashboardStore _store;

    public StaleFiguresTests() => _store = new DashboardStore(_server, _server, _server);

    [Fact]
    public async Task ACounterLaneWhoseTotalIsNotKnown_SaysSoAndKeepsItsWindow()
    {
        // Far apart, so that the last total is well before the window that ends now.
        _server.StepMs = 100_000;
        await CONNECT();
        SAMPLE(Sessions("10"));
        SAMPLE(Sessions("20"));
        for (int i = 0; i < 10; i++)
        {
            SAMPLE(Sessions("null"));
        }

        string html = await RENDER<MetricLanes>(new() { [nameof(MetricLanes.Specs)] = new[] { new LaneSpec("Stores", Stores) } });

        Assert.Contains("— total", html, StringComparison.Ordinal);
        Assert.Contains(">" + UiFormat.Time(_store.History.LatestTime - 300_000) + "</span>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheTotalBesideARateOnAMetricPage_IsNotKnownOnceItStopped()
    {
        await CONNECT();
        _server.Report = Sessions("10");
        using IDisposable watch = _store.Watch(RuntimeObservationTargets.SESSIONS);
        SAMPLE(Sessions("20"));
        SAMPLE(Sessions("null"));

        string html = await RENDER<MetricPage>([], "metric?p=" + Stores);

        Assert.Contains("— total", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Dispatch queue")]
    [InlineData("CPU")]
    [InlineData("Thread pool")]
    public async Task AToneOfTheOverview_GoesWithItsNumber(string lane)
    {
        await CONNECT();

        // All four processors busy, a long queue and handlers that go on failing.
        for (int i = 1; i <= 24; i++)
        {
            SAMPLE(Busy(i, (i * 4000).ToString(CultureInfo.InvariantCulture), "500", (i * 5).ToString(CultureInfo.InvariantCulture)));
        }

        Assert.Contains("uilanes__tone", LANE(await RENDER<Overview>([]), lane), StringComparison.Ordinal);

        SAMPLE(Busy(25, "null", "null", "null"));

        Assert.DoesNotContain("uilanes__tone", LANE(await RENDER<Overview>([]), lane), StringComparison.Ordinal);
    }

    private static string Sessions(string total) => "{\"Sessions\":{\"TotalStoresAttempted\":" + total + "}}";

    private static string Busy(int second, string cpuMs, string queued, string errors)
        => "{\"Process\":{\"UptimeMs\":" + (1_000_000 + (second * 1000)).ToString(CultureInfo.InvariantCulture)
            + ",\"ProcessorCount\":4,\"CpuTimeMs\":" + cpuMs + ",\"ThreadPoolThreads\":8,\"ThreadPoolPendingItems\":" + queued
            + "},\"Dispatch\":{\"TotalPackets\":1,\"PipelineMetrics\":{\"TotalErrors\":" + errors + "}}}";

    // The markup of one lane, found by its label.
    private static string LANE(string html, string label)
        => Assert.Single(html.Split("class=\"uilanes__lane"), part => part.Contains("aria-label=\"" + label + " over time\"", StringComparison.Ordinal));

    private async Task CONNECT() => Assert.True(await _store.ConnectAsync(new ServerEndpoint(), FakeServer.Key, false), "connected");

    // A watch of a section beyond the basics samples at once.
    private void SAMPLE(string report)
    {
        _server.Report = report;
        _store.Watch(RuntimeObservationTargets.SESSIONS).Dispose();
    }

    private async Task<string> RENDER<T>(Dictionary<string, object?> parameters, string address = "")
        where T : IComponent
    {
        ServiceCollection services = new();
        services.AddSingleton<NavigationManager>(new Address(address)).AddSupplyValueFromQueryProvider();
        services.AddSingleton<IJSRuntime, NoScript>().AddSingleton<UiLanguage>().AddSingleton(_store).AddSingleton(TimeProvider.System);
        services.AddSingleton<HealthMonitor>().AddSingleton<FieldNames>().AddSingleton<MetricNames>();
        services.AddSingleton(typeof(IStringLocalizer<>), typeof(ResxStringLocalizer<>));
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using HtmlRenderer renderer = new(provider, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () => WebUtility.HtmlDecode(
            (await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters))).ToHtmlString()));
    }

    private sealed class Address : NavigationManager
    {
        public Address(string relative) => Initialize("http://localhost/", "http://localhost/" + relative);
    }

    private sealed class NoScript : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new NotSupportedException();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw new NotSupportedException();
    }
}
