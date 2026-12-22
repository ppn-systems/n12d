// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Application.History.Export;

/// <summary>
/// How the metrics of an export are chosen.
/// </summary>
public enum HistoryExportSource
{
    /// <summary>By ready-made groups.</summary>
    Groups,

    /// <summary>Those on the charts.</summary>
    Charts,

    /// <summary>One by one.</summary>
    Picked,
}
