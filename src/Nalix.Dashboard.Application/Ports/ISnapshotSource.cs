// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Application.Ports;

/// <summary>
/// Samples the live state of the connected server.
/// </summary>
public interface ISnapshotSource
{
    /// <summary>
    /// Requests one snapshot of the selected sections.
    /// </summary>
    /// <param name="targets">The sections to sample.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The parsed snapshot.</returns>
    Task<ObservationSnapshot> SampleAsync(RuntimeObservationTargets targets, CancellationToken ct);
}
