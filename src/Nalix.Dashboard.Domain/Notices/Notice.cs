// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Notices;

/// <summary>
/// A message for people: what to say, not how. It is put into words when shown, so it follows the language.
/// </summary>
/// <param name="Code">What happened.</param>
/// <param name="Args">The details, in the order <see cref="NoticeCode"/> documents. A detail may be a notice itself.</param>
public sealed record Notice(NoticeCode Code, params object[] Args)
{
    /// <summary>Describes a failure.</summary>
    /// <param name="error">The exception.</param>
    /// <returns>Its own notice, or its message as it is.</returns>
    public static Notice From(Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error switch
        {
            NoticeException known => known.Notice,
            TimeoutException => new Notice(NoticeCode.TimedOut),
            _ => new Notice(NoticeCode.Raw, error.Message),
        };
    }

    /// <inheritdoc/>
    public override string ToString() => Args.Length == 0 ? Code.ToString() : $"{Code}: {string.Join(", ", Args)}";
}
