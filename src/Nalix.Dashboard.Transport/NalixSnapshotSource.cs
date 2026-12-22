// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Observability.Contracts;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Nalix.Dashboard.Transport;

/// <summary>
/// <see cref="ISnapshotSource"/> that samples over the open Nalix session.
/// </summary>
/// <param name="connection">The connection.</param>
public sealed class NalixSnapshotSource(NalixObservabilityConnection connection) : ISnapshotSource
{
    private readonly ReportJsonReader _reader = new();

    /// <inheritdoc/>
    public Task<ObservationSnapshot> SampleAsync(RuntimeObservationTargets targets, CancellationToken ct)
        => connection.ExchangeAsync((session, timeoutMs) => SAMPLE(session, timeoutMs, targets, ct), ct);

    private async Task<ObservationSnapshot> SAMPLE(WebSocketSession session, int timeoutMs, RuntimeObservationTargets targets, CancellationToken ct)
    {
        // One request; a snapshot larger than the server's payload budget (≈96 KiB, under the 128 KiB frame
        // limit) arrives as several chunks sharing the request's sequence id, each holding some sections.
        using RuntimeObservation request = RuntimeObservation.Create();
        request.Initialize(RuntimeObservationStage.REQUEST, targets);

        RuntimeObservationTargets received = RuntimeObservationTargets.NONE;
        List<ReportNode> sections = [];
        long sampledAt = 0;
        int payloadBytes = 0;
        long started = Stopwatch.GetTimestamp();

        await foreach (RuntimeObservation chunk in session.StreamAsync<RuntimeObservation>(
            request,
            RequestOptions.Default.WithTimeout(timeoutMs).WithEncrypt(),
            ct,
            inactivityTimeoutMs: timeoutMs))
        {
            using (chunk)
            {
                if (chunk.Reason is not ProtocolReason.NONE and not ProtocolReason.NOT_FOUND)
                {
                    throw new ObservabilityException(new Notice(NoticeCode.SamplingRefused, chunk.Reason), chunk.Reason);
                }

                ReadOnlySpan<byte> payload = chunk.ObservationData.Span;
                sampledAt = sampledAt == 0 ? chunk.SampledAt : sampledAt;
                payloadBytes += payload.Length;
                sections.AddRange(_reader.Parse(payload).Children);
                if (chunk.Reason == ProtocolReason.NONE)
                {
                    received |= chunk.Targets;
                }
            }
        }

        double roundTripMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        ReportNode root = ReportNode.CreateObject(string.Empty, [.. sections]);
        return new ObservationSnapshot(sampledAt, received, root, payloadBytes, roundTripMs);
    }
}
