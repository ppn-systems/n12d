// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Notices;

/// <summary>
/// Everything the inner layers can tell a person. The words live in the user interface, one text per language.
/// </summary>
public enum NoticeCode : byte
{
    /// <summary>Text from outside the dashboard, shown as it came: {0}.</summary>
    Raw,

    /// <summary>The server did not answer in time.</summary>
    TimedOut,

    /// <summary>No connection to the server could be opened.</summary>
    Unreachable,

    /// <summary>The access key is not {0} hexadecimal characters.</summary>
    KeyMalformed,

    /// <summary>The server refused the access key.</summary>
    KeyRejected,

    /// <summary>The server refused access, with reason {0}.</summary>
    AccessDenied,

    /// <summary>There is no open connection.</summary>
    NotConnected,

    /// <summary>Connected to {0}.</summary>
    Connected,

    /// <summary>Disconnected by the user.</summary>
    Disconnected,

    /// <summary>Connecting to {0} failed because of {1}.</summary>
    ConnectFailed,

    /// <summary>The connection was lost because of {0}.</summary>
    ConnectionLost,

    /// <summary>One sample failed because of {0}.</summary>
    SampleFailed,

    /// <summary>The server could not sample, with reason {0}.</summary>
    SamplingRefused,

    /// <summary>Sampling was paused.</summary>
    SamplingPaused,

    /// <summary>Sampling goes on.</summary>
    SamplingResumed,

    /// <summary>A recording started.</summary>
    RecordingStarted,

    /// <summary>A recording stopped with {0} samples of {1} metrics.</summary>
    RecordingStopped,

    /// <summary>The server does not record history.</summary>
    HistoryDisabled,

    /// <summary>The server could not read its history, with reason {0}.</summary>
    HistoryRefused,

    /// <summary>A custom range misses an end.</summary>
    RangeIncomplete,

    /// <summary>A custom range ends before it starts.</summary>
    RangeReversed,

    /// <summary>The connection was lost while an answer was on its way.</summary>
    AnswerLost,

    /// <summary>No metric is chosen for an export.</summary>
    ExportNoMetrics,

    /// <summary>Nothing is recorded for what an export asks for.</summary>
    ExportEmpty,

    /// <summary>An export has more than the {0} rows a spreadsheet holds.</summary>
    ExportTooLong,

    /// <summary>An export stopped after {0} percent because of {1}; no file was saved.</summary>
    ExportFailed,

    /// <summary>The server answered a piece of an export with other times than asked.</summary>
    ExportMismatch,

    /// <summary>A brief value of {0} where {1} is usual.</summary>
    Spike,

    /// <summary>Brief values of up to {0} where {1} is usual, {2} times.</summary>
    Spikes,

    /// <summary>Answers that were slow now and then, up to {0} where {1} is usual, {2} times; measured from here.</summary>
    SlowAnswers,

    /// <summary>Growth of {0} per minute over {1} minutes.</summary>
    Rising,

    /// <summary>A value of {0} held for {1}, where {2} is usual.</summary>
    StaysHigh,

    /// <summary>A value of {0} held for {1}, and never anything else.</summary>
    AlwaysHigh,

    /// <summary>A value fell to {0} from the usual {1}.</summary>
    Fell,

    /// <summary>Something occurred {0} more times within {1}.</summary>
    Recurring,

    /// <summary>Something occurred {0} times at once.</summary>
    Occurred,

    /// <summary>A value of {0}, above the limit of {1} for the last {2}.</summary>
    AboveLimit,

    /// <summary>A value of {0}, below the limit of {1} for the last {2}.</summary>
    BelowLimit,

    /// <summary>A breach that ended: it peaked at {0}, above the limit of {1}, and lasted {2}.</summary>
    WasAboveLimit,

    /// <summary>A breach that ended: it fell to {0}, below the limit of {1}, and lasted {2}.</summary>
    WasBelowLimit,

    /// <summary>A breach going on now with samples within the limit in it: up to {0} in the last {2}, above the limit of {1} on and off.</summary>
    AboveLimitOnAndOff,

    /// <summary>A breach going on now with samples within the limit in it: down to {0} in the last {2}, below the limit of {1} on and off.</summary>
    BelowLimitOnAndOff,

    /// <summary>A breach that ended: it went on and off above the limit of {1} for {2} and peaked at {0}.</summary>
    WasAboveLimitOnAndOff,

    /// <summary>A breach that ended: it went on and off below the limit of {1} for {2} and fell to {0}.</summary>
    WasBelowLimitOnAndOff
}
