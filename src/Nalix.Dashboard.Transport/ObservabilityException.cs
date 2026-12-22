// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Abstractions.Networking.Protocols;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Transport;

/// <summary>
/// A request the observability extension refused.
/// </summary>
public sealed class ObservabilityException : NoticeException
{
    /// <summary>Initializes an exception without details.</summary>
    public ObservabilityException()
    {
    }

    /// <summary>Initializes an exception with a text.</summary>
    /// <param name="message">The text.</param>
    public ObservabilityException(string message) : base(message)
    {
    }

    /// <summary>Initializes an exception with a text and its cause.</summary>
    /// <param name="message">The text.</param>
    /// <param name="innerException">The cause.</param>
    public ObservabilityException(string message, Exception innerException) : base(message, innerException)
    {
    }

    /// <summary>Initializes an exception with what to tell and the server's reason.</summary>
    /// <param name="notice">What to tell.</param>
    /// <param name="reason">The server's reason.</param>
    public ObservabilityException(Notice notice, ProtocolReason reason = ProtocolReason.NONE) : base(notice) => Reason = reason;

    /// <summary>Gets the server's reason.</summary>
    public ProtocolReason Reason { get; }
}
