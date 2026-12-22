// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Controls;
using Nalix.Dashboard.Controls.Charting;
using Nalix.Dashboard.Tests.TestSupport;

namespace Nalix.Dashboard.Tests.Controls;

/// <summary>
/// Tests for UiCharting.
/// </summary>
public sealed class UiChartingTests
{
    [Test]
    public void Axis_RoundsToReadableSteps()
    {
        Check.Equal(new UiAxis(0, 100), UiAxis.Fit(0, 87, 4, binary: false));
        Check.Equal(new UiAxis(0, 3072), UiAxis.Fit(0, 3000, 4, binary: true));
        Check.True(UiAxis.Fit(-5, 5, 4, binary: false).Low < -5, "negative data is padded, not anchored at zero");
    }

    [Test]
    public void Decimator_KeepsASingleSampleSpike()
    {
        double[] values = new double[5000];
        values[3210] = 99;
        values[10] = double.NaN;
        List<int> picked = [];
        UiDecimator.Pick(values, 240, picked);
        Check.True(picked.Count <= 240, "within the budget");
        Check.True(picked.Contains(3210), "spike kept");
        Check.True(!picked.Contains(10), "gaps skipped");
        Check.True(picked.Zip(picked.Skip(1)).All(static p => p.First < p.Second), "ascending");
    }

    [Test]
    public void Tracer_ScalesToTheViewBoxAndClosesTheArea()
    {
        (string line, string area) = new UiTracer().Trace([1000, 1500, 2000], [0, 50, 100], 1000, 2000, new UiAxis(0, 100), 240);
        Check.Equal("0 2000 1000 1000 2000 0", line);
        Check.Equal(line + " 2000 2000 0 2000", area);
    }

    [Test]
    public void Tracer_DrawsNothingWithoutFiniteValues()
        => Check.Equal((string.Empty, string.Empty), new UiTracer().Trace([1, 2], [double.NaN, double.NaN], 1, 2, new UiAxis(0, 1), 240));

    [Test]
    public void Series_ReadsTheNearestSample()
    {
        UiChartSeries series = new("x", new long[] { 100, 200, 300 }, new double[] { 1, 2, 3 }, UiTone.Accent);
        Check.Equal(1d, series.At(0));
        Check.Equal(2d, series.At(240));
        Check.Equal(3d, series.At(260));
        Check.Equal(3d, series.At(900));
        Check.True(double.IsNaN(new UiChartSeries("y", default, default, UiTone.Accent).At(5)), "an empty series has no value");
    }
}
