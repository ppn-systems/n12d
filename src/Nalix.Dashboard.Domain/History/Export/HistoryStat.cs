// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.History.Export;

/// <summary>
/// What a number in an exported row is.
/// </summary>
public enum HistoryStat : byte
{
    /// <summary>One recorded sample.</summary>
    Value,

    /// <summary>The average of a bucket.</summary>
    Average,

    /// <summary>The lowest sample of a bucket.</summary>
    Minimum,

    /// <summary>The highest sample of a bucket.</summary>
    Maximum
}
