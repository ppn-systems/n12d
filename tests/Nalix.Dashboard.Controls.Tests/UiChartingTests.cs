// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Controls.Charting;

namespace Nalix.Dashboard.Controls.Tests;

/// <summary>
/// Tests for UiCharting.
/// </summary>
public sealed class UiChartingTests
{
    [Fact]
    public void Axis_RoundsToReadableSteps()
    {
        Assert.Equal(new UiAxis(0, 100), UiAxis.Fit(0, 87, 4, binary: false));
        Assert.Equal(new UiAxis(0, 3072), UiAxis.Fit(0, 3000, 4, binary: true));
        Assert.True(UiAxis.Fit(-5, 5, 4, binary: false).Low < -5, "negative data is padded, not anchored at zero");
    }

    [Fact]
    public void Decimator_KeepsASingleSampleSpike()
    {
        double[] values = new double[5000];
        values[3210] = 99;
        values[10] = double.NaN;
        List<int> picked = [];
        UiDecimator.Pick(values, 240, picked);
        Assert.True(picked.Count <= 240, "within the budget");
        Assert.True(picked.Contains(3210), "spike kept");
        Assert.False(picked.Contains(10), "gaps skipped");
        Assert.True(picked.Zip(picked.Skip(1)).All(static p => p.First < p.Second), "ascending");
    }

    [Fact]
    public void Tracer_ScalesToTheViewBoxAndClosesTheArea()
    {
        (string line, string area) = new UiTracer().Trace([1000, 1500, 2000], [0, 50, 100], 1000, 2000, new UiAxis(0, 100), 240);
        Assert.Equal("M0 2000 1000 1000 2000 0", line);
        Assert.Equal(line + " 2000 2000 0 2000Z", area);
    }

    [Fact]
    public void Tracer_StopsAtAGapAndShowsALoneSampleAsADot()
    {
        (string line, string area) = new UiTracer().Trace([0, 100, 500, 900, 1000], [0, 0, 100, 0, 0], 0, 1000, new UiAxis(0, 100), 240, [2, 3]);
        Assert.Equal("M0 2000 200 2000 M1000 0 1000 0 M1800 2000 2000 2000", line);
        Assert.Equal("M0 2000 200 2000 200 2000 0 2000ZM1800 2000 2000 2000 2000 2000 1800 2000Z", area);
    }

    [Fact]
    public void Tracer_DrawsUpToTheGapEvenWhenThoseSamplesWereNotPicked()
    {
        // 1000 samples in 10 points; the gap lies between two samples nobody would pick.
        const int Count = 1000;
        long[] times = new long[Count];
        double[] values = new double[Count];
        for (int i = 0; i < Count; i++)
        {
            times[i] = i < 555 ? i : i + 1000;
            values[i] = i % 100 == 1 ? 100 : i % 100 == 2 ? 0 : 50;
        }

        (string line, _) = new UiTracer().Trace(times, values, 0, 2000, new UiAxis(0, 100), 10, [555]);
        string[] runs = line.Split('M', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, runs.Length);
        Assert.EndsWith("554 1000", runs[0].Trim(), StringComparison.Ordinal);
        Assert.StartsWith("1555 1000", runs[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Tracer_SurvivesAnyGaps()
    {
        Random random = new(7);
        UiTracer tracer = new();
        for (int round = 0; round < 500; round++)
        {
            int count = random.Next(1, 400);
            long[] times = [.. Enumerable.Range(0, count).Select(static i => (long)i)];
            double[] values = [.. times.Select(_ => random.Next(4) == 0 ? double.NaN : random.NextDouble())];
            int[] breaks = [.. Enumerable.Range(1, count).Where(i => i < count && random.Next(1 + (round % 9)) == 0)];
            (string line, _) = tracer.Trace(times, values, 0, count, new UiAxis(0, 1), 40, breaks);
            Assert.True(line.Count(static c => c == 'M') <= breaks.Length + 1, "at most one run more than there are gaps");
            double[] xs = [.. line.Replace("M", string.Empty, StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(static (_, i) => i % 2 == 0).Select(double.Parse)];
            Assert.True(xs.Zip(xs.Skip(1)).All(static p => p.First <= p.Second), "never backwards");
        }
    }

    [Fact]
    public void Tracer_DrawsNothingWithoutFiniteValues()
        => Assert.Equal((string.Empty, string.Empty), new UiTracer().Trace([1, 2], [double.NaN, double.NaN], 1, 2, new UiAxis(0, 1), 240));

    [Fact]
    public void Series_ReadsTheNearestSample()
    {
        UiChartSeries series = new("x", new long[] { 100, 200, 300 }, new double[] { 1, 2, 3 }, UiTone.Accent);
        Assert.Equal(1d, series.At(0));
        Assert.Equal(2d, series.At(240));
        Assert.Equal(3d, series.At(260));
        Assert.Equal(3d, series.At(900));
        UiChartSeries broken = series with { Breaks = new[] { 2 } };
        Assert.True(double.IsNaN(broken.At(201)) && double.IsNaN(broken.At(299)), "nothing to read in a gap");
        Assert.Equal(2d, broken.At(200));
        Assert.Equal(3d, broken.At(300));
        Assert.Equal(1d, broken.At(120));
        Assert.Equal(3d, broken.At(900));
        Assert.True(double.IsNaN(new UiChartSeries("y", default, default, UiTone.Accent).At(5)), "an empty series has no value");
    }
}
