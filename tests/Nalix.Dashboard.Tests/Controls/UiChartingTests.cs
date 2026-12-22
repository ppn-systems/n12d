// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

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
        UiDecimator.Pick(values, values.Length, 240, picked);
        Check.True(picked.Count <= 240, "within the budget");
        Check.True(picked.Contains(3210), "spike kept");
        Check.True(!picked.Contains(10), "gaps skipped");
        Check.True(picked.Zip(picked.Skip(1)).All(static p => p.First < p.Second), "ascending");
    }
}
