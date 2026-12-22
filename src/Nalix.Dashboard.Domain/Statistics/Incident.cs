// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Statistics;

/// <summary>
/// What the detectors agree on about incidents.
/// </summary>
internal static class Incident
{
    /// <summary>Repeats closer together than this, in milliseconds, are one incident.</summary>
    public const long FoldMs = 120_000;
}
