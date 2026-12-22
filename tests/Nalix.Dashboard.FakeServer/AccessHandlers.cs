// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Abstractions;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Abstractions.Primitives;
using Nalix.Abstractions.Security;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.FakeServer;

/// <summary>
/// Answers opcode <c>0x00FF</c>: the right key makes the connection an observer, any other one is refused.
/// </summary>
/// <param name="key">The access key.</param>
[PacketHandler("N12d.FakeAccess")]
public sealed class AccessHandlers(Bytes32 key)
{
    /// <summary>Checks the key of a request.</summary>
    /// <param name="context">The request.</param>
    /// <returns>The answer.</returns>
    [PacketEncryption(true)]
    [ReservedOpcodePermitted]
    [PacketPermission(PermissionLevel.NONE)]
    [PacketOpcode(ProtocolOpCode.OBSERVABILITY_ACCESS)]
    public ValueTask<ObservabilityAccess> HandleAsync(IPacketContext<ObservabilityAccess> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ObservabilityAccess request = context.Packet;
        ObservabilityAccess response = ObservabilityAccess.Create();

        if (request.Stage != ObservabilityAccessStage.REQUEST || !request.Validate(out _))
        {
            response.Initialize(ObservabilityAccessStage.RESPONSE, ProtocolReason.MALFORMED_PACKET);
        }
        else if (request.AccessKey != key)
        {
            response.Initialize(ObservabilityAccessStage.RESPONSE, ProtocolReason.UNAUTHORIZED);
        }
        else
        {
            context.Connection.Level = PermissionLevel.OBSERVER;
            response.Initialize(ObservabilityAccessStage.RESPONSE, accessLevel: PermissionLevel.OBSERVER);
        }

        return ValueTask.FromResult(response);
    }
}
