// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Controls.Charting;

/// <summary>
/// Chooses the value range of a chart so that grid lines fall on readable numbers.
/// </summary>
/// <param name="Low">The value at the bottom.</param>
/// <param name="High">The value at the top.</param>
public readonly record struct UiAxis(double Low, double High)
{
    private static readonly double[] s_factors = [1d, 1.5d, 2d, 2.5d, 3d, 4d, 5d, 6d, 7.5d, 10d];

    /// <summary>Gets the distance between the ends.</summary>
    public double Span => High - Low;

    /// <summary>
    /// Fits an axis around the data. Non-negative data is anchored at zero.
    /// </summary>
    /// <param name="min">The lowest value.</param>
    /// <param name="max">The highest value.</param>
    /// <param name="steps">The number of gaps between grid lines.</param>
    /// <param name="binary">Whether steps are powers of two, for bytes.</param>
    /// <returns>The axis.</returns>
    public static UiAxis Fit(double min, double max, int steps, bool binary)
    {
        if (min >= 0)
        {
            return new UiAxis(0, Step((max > 0 ? max : 1d) / steps, binary) * steps);
        }

        double pad = max > min ? (max - min) * 0.05 : Math.Max(Math.Abs(max) * 0.05, 1d);
        return new UiAxis(min - pad, max + pad);
    }

    /// <summary>Gets the smallest readable step that is at least <paramref name="raw"/>.</summary>
    /// <param name="raw">The step that would fit exactly.</param>
    /// <param name="binary">Whether steps are powers of two, for bytes.</param>
    /// <returns>The step.</returns>
    public static double Step(double raw, bool binary)
    {
        if (binary)
        {
            double power = Math.Pow(2d, Math.Floor(Math.Log2(Math.Max(raw, 1d))));
            return raw <= power ? power : raw <= power * 1.5d ? power * 1.5d : power * 2d;
        }

        double magnitude = Math.Pow(10d, Math.Floor(Math.Log10(raw)));
        foreach (double factor in s_factors)
        {
            if (raw <= factor * magnitude * (1d + 1e-9))
            {
                return factor * magnitude;
            }
        }

        return 10d * magnitude;
    }
}
