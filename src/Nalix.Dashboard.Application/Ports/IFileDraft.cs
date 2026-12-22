// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Application.Ports;

/// <summary>
/// A file on its way to the user, held by the browser and not by the app. Disposing it unsaved throws it away, so a
/// file that was not finished never looks like one that was.
/// </summary>
public interface IFileDraft : IAsyncDisposable
{
    /// <summary>Adds bytes at the end.</summary>
    /// <param name="content">The bytes; they are copied before the task completes.</param>
    /// <returns>A task completing when added.</returns>
    ValueTask AppendAsync(ReadOnlyMemory<byte> content);

    /// <summary>Downloads the file.</summary>
    /// <param name="fileName">The suggested file name.</param>
    /// <param name="contentType">The MIME type.</param>
    /// <returns>A task completing when the download is triggered.</returns>
    ValueTask SaveAsync(string fileName, string contentType);
}
