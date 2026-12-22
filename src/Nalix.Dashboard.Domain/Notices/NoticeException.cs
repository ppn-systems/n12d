// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Notices;

/// <summary>
/// A failure that people are told about.
/// </summary>
public class NoticeException : Exception
{
    /// <summary>Initializes an exception without details.</summary>
    public NoticeException() : this(string.Empty)
    {
    }

    /// <summary>Initializes an exception from a text of unknown origin.</summary>
    /// <param name="message">The text.</param>
    public NoticeException(string message) : base(message) => Notice = new Notice(NoticeCode.Raw, message);

    /// <summary>Initializes an exception from a text of unknown origin.</summary>
    /// <param name="message">The text.</param>
    /// <param name="innerException">The cause.</param>
    public NoticeException(string message, Exception innerException) : base(message, innerException) => Notice = new Notice(NoticeCode.Raw, message);

    /// <summary>Initializes an exception with a notice.</summary>
    /// <param name="notice">What to tell.</param>
    public NoticeException(Notice notice) : base(notice?.ToString()) => Notice = notice ?? throw new ArgumentNullException(nameof(notice));

    /// <summary>Gets what to tell.</summary>
    public Notice Notice { get; }
}
