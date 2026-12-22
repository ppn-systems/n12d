// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Abstractions.Exceptions;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.History;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Observability.Contracts;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Nalix.Dashboard.Transport;

/// <summary>
/// <see cref="IHistoryReader"/> that queries over the open Nalix session.
/// </summary>
/// <param name="connection">The connection.</param>
public sealed class NalixHistoryReader(NalixObservabilityConnection connection) : IHistoryReader
{
    // The server reads its recordings from disk, which can take longer than a live sample.
    private const int MinimumTimeoutMs = 15_000;

    /// <inheritdoc/>
    public async Task<HistoryCatalog> GetHistoryCatalogAsync(long from, long to, CancellationToken ct)
        => HistoryCodec.ReadCatalog(await QUERY(HistoryCodec.WriteQuery(from, to, 0, []), ct));

    /// <inheritdoc/>
    public async Task<HistorySeries> GetHistoryAsync(long from, long to, int points, IReadOnlyList<string> metrics, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        return metrics.Count == 0
            ? new HistorySeries(from, to, 0, [], [])
            : HistoryCodec.ReadSeries(await QUERY(HistoryCodec.WriteQuery(from, to, points, metrics), ct), metrics);
    }

    private async Task<byte[]> QUERY(ReadOnlyMemory<byte> query, CancellationToken ct)
    {
        try
        {
            return await connection.ExchangeAsync((session, timeoutMs) => SEND(session, timeoutMs, query, ct), ct);
        }
        catch (NetworkException)
        {
            throw new ObservabilityException(new Notice(NoticeCode.AnswerLost));
        }
    }

    private static async Task<byte[]> SEND(WebSocketSession session, int timeoutMs, ReadOnlyMemory<byte> query, CancellationToken ct)
    {
        using RuntimeObservation request = RuntimeObservation.Create();
        request.Initialize(RuntimeObservationStage.HISTORY_REQUEST, RuntimeObservationTargets.NONE, observationData: query);

        using RuntimeObservation response = await session.RequestAsync<RuntimeObservation>(
            request,
            RequestOptions.Default.WithTimeout(Math.Max(timeoutMs, MinimumTimeoutMs)).WithEncrypt(),
            predicate: static p => p.Stage == RuntimeObservationStage.HISTORY_RESPONSE,
            ct);

        if (response.Reason != ProtocolReason.NONE)
        {
            throw new ObservabilityException(
                response.Reason == ProtocolReason.OPERATION_UNSUPPORTED ? new Notice(NoticeCode.HistoryDisabled) : new Notice(NoticeCode.HistoryRefused, response.Reason),
                response.Reason);
        }

        // The packet returns its buffer to the pool on dispose, so the caller must own a copy.
        return response.ObservationData.ToArray();
    }
}
