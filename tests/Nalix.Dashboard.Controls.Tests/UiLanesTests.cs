// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using Nalix.Dashboard.Controls.Localization;

namespace Nalix.Dashboard.Controls.Tests;

/// <summary>
/// Renders <see cref="UiLanes"/> to HTML.
/// </summary>
public sealed class UiLanesTests
{
    [Theory]
    [InlineData(null, ">40<")]
    [InlineData(12.0, ">12<")]
    [InlineData(double.NaN, ">—<")]
    public async Task HeadlineNumber_IsTheOneOfNowWhenThereIsOne(double? now, string shown)
    {
        ServiceCollection services = new();
        services.AddSingleton<UiLanguage>().AddSingleton<IJSRuntime, NoScript>();
        services.AddSingleton(typeof(IStringLocalizer<>), typeof(ResxStringLocalizer<>));
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using HtmlRenderer renderer = new(provider, NullLoggerFactory.Instance);
        UiLane lane = new("P95", [new UiChartSeries("P95", new long[] { 1 }, new double[] { 40 }, UiTone.Accent)], static v => UiFormat.Number(v))
        {
            Now = now,
        };

        string html = await renderer.Dispatcher.InvokeAsync(async () => WebUtility.HtmlDecode((await renderer.RenderComponentAsync<UiLanes>(
            ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(UiLanes.Lanes)] = new[] { lane } }))).ToHtmlString()));

        Assert.Contains("class=\"uilanes__value\"" , html, StringComparison.Ordinal);
        Assert.Contains(shown, html[html.IndexOf("uilanes__value", StringComparison.Ordinal)..html.IndexOf("uilanes__note", StringComparison.Ordinal)], StringComparison.Ordinal);
    }

    private sealed class NoScript : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new NotSupportedException();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw new NotSupportedException();
    }
}
