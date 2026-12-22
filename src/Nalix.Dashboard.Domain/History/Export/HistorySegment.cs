// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.History.Export;

/// <summary>
/// A stretch of recorded time that is read in buckets of one width.
/// </summary>
/// <param name="From">The start of the first bucket, Unix milliseconds.</param>
/// <param name="Last">The last recorded time that is wanted, Unix milliseconds.</param>
/// <param name="StepMs">The bucket width.</param>
public readonly record struct HistorySegment(long From, long Last, long StepMs)
{
    /// <summary>Gets the number of buckets.</summary>
    public long Buckets => ((Last - From) / StepMs) + 1;
}
