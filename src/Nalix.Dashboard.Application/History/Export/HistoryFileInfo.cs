// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.History.Export;

namespace Nalix.Dashboard.Application.History.Export;

/// <summary>
/// What an exported file says about itself.
/// </summary>
/// <param name="Request">What was asked for.</param>
/// <param name="Server">What the server is called on screen.</param>
/// <param name="IntervalMs">The recording interval of the server.</param>
/// <param name="Zone">The time zone of the times in the file.</param>
/// <param name="Names">The names of the metrics, in the order of the request.</param>
/// <param name="Texts">The words of the file.</param>
public sealed record HistoryFileInfo(
    HistoryExportRequest Request, string Server, long IntervalMs, TimeZoneInfo Zone, IReadOnlyList<string> Names, HistoryFileTexts Texts);
