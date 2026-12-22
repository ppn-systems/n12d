// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Application;

/// <summary>
/// What changed in <see cref="DashboardStore"/>, so a view re-renders only for what it shows.
/// </summary>
[Flags]
public enum StoreChange
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>A new sample arrived, or the metric history was cleared.</summary>
    Samples = 1,

    /// <summary>The connection status, error or reconnect state, or the saved servers.</summary>
    Connection = 2,

    /// <summary>The preferences, or whether sampling is paused.</summary>
    Settings = 4,

    /// <summary>A recording started or stopped.</summary>
    Recording = 8,

    /// <summary>Everything.</summary>
    All = Samples | Connection | Settings | Recording
}
