// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Nalix.Dashboard.Controls.Charting;

/// <summary>
/// Reports where a mouse, finger or arrow key points on the plots inside an element
/// (<c>wwwroot/js/plot.js</c>).
/// </summary>
/// <remarks>
/// The script moves the guide line itself, so it never lags; .NET is called only to read the values, at most once
/// a frame. Plots are the elements marked <c>data-plot</c>.
/// </remarks>
/// <param name="js">The JavaScript runtime.</param>
/// <param name="onPoint">Receives the position across the plot, 0 to 1, or <see langword="null"/> when nothing is pointed at.</param>
public sealed class UiPlotPointer(IJSRuntime js, Action<double?> onPoint) : IAsyncDisposable
{
    private DotNetObjectReference<UiPlotPointer>? _self;
    private IJSObjectReference? _attached;
    private bool _disposed;

    /// <summary>Starts listening.</summary>
    /// <param name="root">The element that holds the plots.</param>
    /// <returns>A task.</returns>
    public async Task AttachAsync(ElementReference root)
    {
        _self = DotNetObjectReference.Create(this);
        IJSObjectReference module = await js.InvokeAsync<IJSObjectReference>("import", "./_content/Nalix.Dashboard.Controls/js/plot.js");
        if (_disposed)
        {
            // The view closed while the script was loading.
            await module.DisposeAsync();
            return;
        }

        IJSObjectReference attached = await module.InvokeAsync<IJSObjectReference>("attach", root, _self);
        await module.DisposeAsync();
        if (_disposed)
        {
            await RELEASE(attached);
            return;
        }

        _attached = attached;
    }

    /// <summary>Called by the script.</summary>
    /// <param name="fraction">The position, 0 to 1, or a negative number for none.</param>
    [JSInvokable]
    public void Point(double fraction)
    {
        if (!_disposed)
        {
            onPoint(fraction < 0 ? null : fraction);
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        if (_attached is { } attached)
        {
            _attached = null;
            await RELEASE(attached);
        }

        _self?.Dispose();
    }

    private static async Task RELEASE(IJSObjectReference attached)
    {
        await attached.InvokeVoidAsync("detach");
        await attached.DisposeAsync();
    }
}
