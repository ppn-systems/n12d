// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Abstractions;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Abstractions.Security;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.FakeServer;

/// <summary>
/// Answers opcode <c>0x00FE</c>: live snapshots, in several chunks when many sections are asked for, and recorded history.
/// </summary>
/// <param name="reports">The live reports.</param>
/// <param name="history">The recorded history.</param>
[PacketHandler("N12d.FakeObservation")]
public sealed class ObservationHandlers(FakeReports reports, FakeHistory history)
{
    /// <summary>Answers a snapshot or history request.</summary>
    /// <param name="context">The request.</param>
    /// <returns>The chunks; the runtime marks the last one as the end of the stream.</returns>
    [PacketEncryption(true)]
    [ReservedOpcodePermitted]
    [PacketOpcode(ProtocolOpCode.RUNTIME_OBSERVATION)]
    [PacketPermission(PermissionLevel.OBSERVER, PermissionEvaluation.StrictMatch)]
    public async IAsyncEnumerable<RuntimeObservation> HandleAsync(IPacketContext<RuntimeObservation> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // The request goes back to its pool after the first yield, so everything is read from it before.
        RuntimeObservation request = context.Packet;
        ushort sequence = request.SequenceId;
        RuntimeObservationStage stage = request.Stage;
        RuntimeObservationTargets targets = request.Targets;
        byte[] query = request.ObservationData.ToArray();
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        if (stage == RuntimeObservationStage.HISTORY_REQUEST)
        {
            byte[]? answer = history.Answer(query, now);
            yield return RESPOND(
                sequence,
                RuntimeObservationStage.HISTORY_RESPONSE,
                RuntimeObservationTargets.NONE,
                answer is null ? ProtocolReason.MALFORMED_PACKET : ProtocolReason.NONE,
                now,
                answer);
            yield break;
        }

        if (stage != RuntimeObservationStage.REQUEST || targets == RuntimeObservationTargets.NONE)
        {
            yield return RESPOND(sequence, RuntimeObservationStage.RESPONSE, targets, ProtocolReason.MALFORMED_PACKET, now, null);
            yield break;
        }

        foreach ((RuntimeObservationTargets written, byte[] payload) in reports.Sample(targets, now))
        {
            ProtocolReason reason = written == RuntimeObservationTargets.NONE ? ProtocolReason.NOT_FOUND : ProtocolReason.NONE;
            yield return RESPOND(sequence, RuntimeObservationStage.RESPONSE, written, reason, now, payload);
        }

        await Task.CompletedTask;
    }

    private static RuntimeObservation RESPOND(
        ushort sequence, RuntimeObservationStage stage, RuntimeObservationTargets targets, ProtocolReason reason, long now, byte[]? payload)
    {
        RuntimeObservation response = RuntimeObservation.Create();
        response.Initialize(stage, targets, reason, now, payload);
        response.SequenceId = sequence;
        return response;
    }
}
