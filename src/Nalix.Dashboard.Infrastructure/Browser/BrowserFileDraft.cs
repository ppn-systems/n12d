// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.JSInterop;
using Nalix.Dashboard.Application.Ports;

namespace Nalix.Dashboard.Infrastructure.Browser;

/// <summary>
/// <see cref="IFileDraft"/> whose bytes wait in the browser's Blob storage (<c>wwwroot/js/file-draft.js</c>).
/// </summary>
/// <param name="draft">The draft on the JavaScript side.</param>
internal sealed class BrowserFileDraft(IJSObjectReference draft) : IFileDraft
{
    /// <inheritdoc/>
    public ValueTask AppendAsync(ReadOnlyMemory<byte> content) => draft.InvokeVoidAsync("append", content.ToArray());

    /// <inheritdoc/>
    public ValueTask SaveAsync(string fileName, string contentType) => draft.InvokeVoidAsync("save", fileName, contentType);

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await draft.InvokeVoidAsync("drop");
        await draft.DisposeAsync();
    }
}
