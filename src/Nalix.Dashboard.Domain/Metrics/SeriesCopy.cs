// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Buffers;

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// The samples of a series, oldest first, in pooled arrays for as long as the analysis reads them.
/// </summary>
internal readonly ref struct SeriesCopy
{
    private readonly long[] _times;
    private readonly double[] _values;
    private readonly int _count;

    public SeriesCopy(MetricSeries series)
    {
        _count = series.Count;
        _times = ArrayPool<long>.Shared.Rent(_count);
        _values = ArrayPool<double>.Shared.Rent(_count);
        series.CopyTo(_times, _values);
    }

    public ReadOnlySpan<long> Times => _times.AsSpan(0, _count);

    public Span<double> Values => _values.AsSpan(0, _count);

    public void Dispose()
    {
        ArrayPool<long>.Shared.Return(_times);
        ArrayPool<double>.Shared.Return(_values);
    }
}
