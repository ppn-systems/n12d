// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Nalix.Dashboard.Controls.Tables;

/// <summary>
/// Connects a table to <c>wwwroot/js/table.js</c>: one click listener for all cells, and the rows in view.
/// </summary>
/// <param name="js">The JavaScript runtime.</param>
/// <param name="onOpen">Receives the position and column of a clicked number.</param>
/// <param name="onView">Receives the first row in view, the number of rows in view, and whether a cell has the focus.</param>
internal sealed class UiTableScript(IJSRuntime js, Func<int, int, Task> onOpen, Action<int, int, bool> onView) : IAsyncDisposable
{
    private DotNetObjectReference<UiTableScript>? _self;
    private IJSObjectReference? _attached;
    private bool _disposed;

    /// <summary>Starts listening.</summary>
    /// <param name="root">The element that scrolls the table.</param>
    /// <returns>A task.</returns>
    public async Task AttachAsync(ElementReference root)
    {
        _self = DotNetObjectReference.Create(this);
        IJSObjectReference module = await js.InvokeAsync<IJSObjectReference>("import", "./_content/Nalix.Dashboard.Controls/js/table.js");
        IJSObjectReference? attached = _disposed ? null : await module.InvokeAsync<IJSObjectReference>("attach", root, _self);
        await module.DisposeAsync();
        if (_disposed && attached is not null)
        {
            // The table closed while the script was loading.
            await RELEASE(attached);
            return;
        }

        _attached = attached;
    }

    /// <summary>Scrolls by a number of rows, so that the rows in view stay where they are when others came or went.</summary>
    /// <param name="rows">The number of rows; negative to scroll up.</param>
    /// <returns>A task.</returns>
    public ValueTask ShiftAsync(int rows) => _attached?.InvokeVoidAsync("shift", rows) ?? ValueTask.CompletedTask;

    /// <summary>Scrolls back to the first row.</summary>
    /// <returns>A task.</returns>
    public ValueTask ResetAsync() => _attached?.InvokeVoidAsync("reset") ?? ValueTask.CompletedTask;

    /// <summary>Called by the script when a number is clicked.</summary>
    /// <param name="row">The position of its row.</param>
    /// <param name="column">Its column.</param>
    /// <returns>A task.</returns>
    [JSInvokable]
    public Task Open(int row, int column) => _disposed ? Task.CompletedTask : onOpen(row, column);

    /// <summary>Called by the script when other rows come into view.</summary>
    /// <param name="top">The first row in view.</param>
    /// <param name="visible">The number of rows in view.</param>
    /// <param name="focused">Whether a cell has the focus.</param>
    [JSInvokable]
    public void View(int top, int visible, bool focused)
    {
        if (!_disposed)
        {
            onView(top, visible, focused);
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
