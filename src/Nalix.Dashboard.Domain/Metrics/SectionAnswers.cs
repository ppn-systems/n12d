// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// Knows when the server last answered for each section, and so which values stand for the present.
/// </summary>
/// <remarks>
/// A value is current when it came with the latest answer for its section. Asking counts as an answer: a section that was
/// asked for and did not come has no current values, and one that was not asked for keeps them. A value of no section,
/// such as the round trip, has to come with the latest sample.
/// </remarks>
internal sealed class SectionAnswers
{
    private readonly Dictionary<string, long> _times = new(StringComparer.Ordinal);
    private long _latest;

    /// <summary>Takes in a sample.</summary>
    /// <param name="snapshot">The sample.</param>
    /// <param name="asked">The sections it was asked for; without them, the ones it has are the ones answered for.</param>
    public void Take(ObservationSnapshot snapshot, RuntimeObservationTargets asked)
    {
        _latest = snapshot.SampledAt;
        if (asked == RuntimeObservationTargets.NONE)
        {
            IReadOnlyList<ReportNode> found = snapshot.Root.Children;
            for (int i = 0; i < found.Count; i++)
            {
                _times[found[i].Name] = _latest;
            }

            return;
        }

        // By index, because enumerating the catalog through its interface would allocate.
        for (int i = 0; i < Sections.All.Count; i++)
        {
            if (Sections.All[i].IsAskedBy(asked))
            {
                _times[Sections.All[i].Key] = _latest;
            }
        }
    }

    /// <summary>Tells whether the latest value of a series is the present one.</summary>
    /// <param name="series">The series.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    public bool IsCurrent(MetricSeries series)
    {
        // Looked up as a span, because every figure on screen asks at every sample.
        int end = series.Path.AsSpan().IndexOfAny('.', '[');
        bool isOfSection = end > 0;
        long answered = isOfSection && _times.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(series.Path.AsSpan(0, end), out long time)
            ? time
            : _latest;
        return series.Count > 0 && series.LatestTime == answered;
    }
}
