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
/// Renders <see cref="UiLanes"/> and <see cref="UiLineChart"/> to HTML.
/// </summary>
public sealed class UiLanesTests
{
    [Theory]
    [InlineData(true, ">40<", ">7<")]
    [InlineData(false, ">—<", ">—<")]
    public async Task HeadlineNumbers_AreTheLatestOnesOnlyWhenTheyAreCurrent(bool isCurrent, string first, string second)
    {
        UiChartSeries one = new("P95", new long[] { 1 }, new double[] { 40 }, UiTone.Accent) { IsCurrent = isCurrent };
        UiChartSeries two = new("P99", new long[] { 1 }, new double[] { 7 }, UiTone.Accent) { IsCurrent = isCurrent };
        UiLane lane = new("P95", [one, two], static v => UiFormat.Number(v));

        string lanes = await RENDER<UiLanes>(nameof(UiLanes.Lanes), new[] { lane });
        string chart = await RENDER<UiLineChart>(nameof(UiLineChart.Series), new[] { one });

        Assert.Contains(first, lanes[lanes.IndexOf("uilanes__value", StringComparison.Ordinal)..lanes.IndexOf("uilanes__note", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains(second, lanes[lanes.IndexOf("uilanes__second", StringComparison.Ordinal)..], StringComparison.Ordinal);
        Assert.Contains(first, chart[chart.IndexOf("uilc__legend", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    private static async Task<string> RENDER<T>(string parameter, object value)
        where T : IComponent
    {
        ServiceCollection services = new();
        services.AddSingleton<UiLanguage>().AddSingleton<IJSRuntime, NoScript>();
        services.AddSingleton(typeof(IStringLocalizer<>), typeof(ResxStringLocalizer<>));
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using HtmlRenderer renderer = new(provider, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () => WebUtility.HtmlDecode((await renderer.RenderComponentAsync<T>(
            ParameterView.FromDictionary(new Dictionary<string, object?> { [parameter] = value }))).ToHtmlString()));
    }

    private sealed class NoScript : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new NotSupportedException();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw new NotSupportedException();
    }
}
