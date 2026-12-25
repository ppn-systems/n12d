// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Reports;

/// <summary>
/// The percentiles of the handler times in the dispatch report, and the seconds they cover.
/// </summary>
/// <remarks>
/// They cover only the last while, so the current report alone says what they are, and only it tells a server that has no
/// number for one from a server that does not send it.
/// </remarks>
public static class HandlerTimes
{
    /// <summary>The metric path of the time that 95 in 100 handlers took at most.</summary>
    public const string P95Path = "Dispatch.PipelineMetrics.P95TimeMs";

    /// <summary>Reads one of the figures from a dispatch report.</summary>
    /// <param name="dispatch">The current dispatch report, or <see langword="null"/> before the first.</param>
    /// <param name="field">The field, for example <c>P95TimeMs</c> or <c>WindowSeconds</c>.</param>
    /// <returns>
    /// The value; NaN when nothing ran in the window; <see langword="null"/> when the server does not send the field, as an
    /// older one does.
    /// </returns>
    public static double? Read(ReportNode? dispatch, string field)
        => dispatch?.Get("PipelineMetrics")?.Get(field) is { } value
            ? value.Kind == ReportNodeKind.Number ? value.Number : double.NaN
            : null;
}
