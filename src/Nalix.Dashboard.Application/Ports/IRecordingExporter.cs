// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Recording;

namespace Nalix.Dashboard.Application.Ports;

/// <summary>
/// Renders a recording as a downloadable file.
/// </summary>
public interface IRecordingExporter
{
    /// <summary>Gets the MIME type of the exported file.</summary>
    string ContentType { get; }

    /// <summary>Gets the file extension, including the dot.</summary>
    string FileExtension { get; }

    /// <summary>Renders <paramref name="table"/>.</summary>
    /// <param name="table">The recording.</param>
    /// <returns>The file bytes.</returns>
    byte[] Export(RecordingTable table);
}
