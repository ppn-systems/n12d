// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Sampling;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Application.Tests.Sampling;

/// <summary>
/// Tests for SectionWatchList.
/// </summary>
public sealed class SectionWatchListTests
{
    [Fact]
    public void Targets_AreTheUnionOfOpenHandles()
    {
        SectionWatchList list = new();
        IDisposable first = list.Add(RuntimeObservationTargets.TASKS | RuntimeObservationTargets.BUFFERS);
        IDisposable second = list.Add(RuntimeObservationTargets.TASKS);
        Assert.Equal(RuntimeObservationTargets.TASKS | RuntimeObservationTargets.BUFFERS, list.Targets);

        first.Dispose();
        first.Dispose();
        Assert.Equal(RuntimeObservationTargets.TASKS, list.Targets);
        second.Dispose();
        Assert.Equal(RuntimeObservationTargets.NONE, list.Targets);
    }
}
