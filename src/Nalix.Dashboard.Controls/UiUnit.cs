// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using Nalix.Dashboard.Domain.Metrics;

namespace Nalix.Dashboard.Controls;

/// <summary>
/// A unit people type and read values in. The counterpart of <see cref="UiFormat.Auto"/>, which only writes.
/// </summary>
/// <param name="Symbol">The symbol, for example <c>GiB</c>; empty for a plain number.</param>
/// <param name="Factor">How much of the metric's own unit one of these is.</param>
/// <param name="Aliases">Other spellings that are understood, in lower case.</param>
public sealed record UiUnit(string Symbol, double Factor, params string[] Aliases)
{
    private const double Kibi = 1024d;
    private const double Mebi = Kibi * Kibi;

    private static readonly UiUnit[] s_bytes = BYTES(1, string.Empty);
    private static readonly UiUnit[] s_mebibytes = BYTES(Mebi, string.Empty);
    private static readonly UiUnit[] s_byteRate = BYTES(1, "/s");
    private static readonly UiUnit[] s_mebibyteRate = BYTES(Mebi, "/s");
    private static readonly UiUnit[] s_milliseconds = DURATIONS(1);
    private static readonly UiUnit[] s_microseconds = DURATIONS(0.001);
    private static readonly UiUnit[] s_seconds = DURATIONS(1000d);
    private static readonly UiUnit[] s_days = DURATIONS(86_400_000d);
    private static readonly UiUnit[] s_percent = [new("%", 1)];
    private static readonly UiUnit[] s_permille = [new("%", 10)]; // read and written as a percentage
    private static readonly UiUnit[] s_rate = [new("/s", 1)];
    private static readonly UiUnit[] s_plain = [new(string.Empty, 1)];

    /// <summary>Gets the units of a metric, smallest first. The name implies them, as in <see cref="UiFormat.Auto"/>.</summary>
    /// <param name="name">The metric name, for example <c>WorkingSetBytes</c>.</param>
    /// <returns>At least one unit.</returns>
    public static IReadOnlyList<UiUnit> For(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return MetricUnit.IsByteRate(name) ? s_byteRate
            : ENDS(name, "MBps") ? s_mebibyteRate
            : MetricUnit.IsByteCount(name) ? s_bytes
            : ENDS(name, "MB") ? s_mebibytes
            : ENDS(name, "Ms") ? s_milliseconds
            : ENDS(name, "Us") ? s_microseconds
            : ENDS(name, "Seconds") || ENDS(name, "Secs") ? s_seconds
            : ENDS(name, "Days") ? s_days
            : name.Contains("Percent", StringComparison.Ordinal) || ENDS(name, "HitRate") || ENDS(name, "RejectionRate") || ENDS(name, "CpuThreshold") ? s_percent
            : ENDS(name, "Permille") ? s_permille
            : UiFormat.IsPerSecond(name) ? s_rate
            : s_plain;
    }

    /// <summary>Chooses the unit that writes a value shortest without rounding it, or else the largest that fits.</summary>
    /// <param name="units">The units, smallest first.</param>
    /// <param name="value">The value in the metric's own unit.</param>
    /// <returns>The index of the unit.</returns>
    public static int Best(IReadOnlyList<UiUnit> units, double value)
    {
        ArgumentNullException.ThrowIfNull(units);
        double magnitude = Math.Abs(value);
        int largest = -1;
        for (int i = units.Count - 1; i >= 0; i--)
        {
            double amount = magnitude / units[i].Factor;
            if (amount < 1)
            {
                continue;
            }

            if (Math.Abs(amount - Math.Round(amount, 2)) <= amount * 1e-9)
            {
                return i;
            }

            largest = Math.Max(largest, i);
        }

        return Math.Max(largest, 0);
    }

    /// <summary>Writes a limit as a person would: <c>1.5 GiB</c>, <c>80%</c>, <c>500 ms</c>.</summary>
    /// <param name="name">The metric name.</param>
    /// <param name="value">The value in the metric's own unit.</param>
    /// <returns>The text, or an em dash for NaN or infinity.</returns>
    public static string Write(string name, double value)
    {
        if (!double.IsFinite(value))
        {
            return UiFormat.Dash;
        }

        IReadOnlyList<UiUnit> units = For(name);
        UiUnit unit = units[Best(units, value)];
        string gap = unit.Symbol.Length > 0 && char.IsLetter(unit.Symbol[0]) ? " " : string.Empty;
        return (value / unit.Factor).ToString("#,0.###", CultureInfo.InvariantCulture) + gap + unit.Symbol;
    }

    /// <summary>
    /// Reads what a person typed: a number with an optional unit. A decimal comma works as well as a decimal point.
    /// </summary>
    /// <param name="units">The units to choose from.</param>
    /// <param name="text">The text, for example <c>1.5 GiB</c>, <c>80</c> or <c>1,5</c>.</param>
    /// <param name="unit">The unit of a bare number; receives the unit that was typed.</param>
    /// <param name="value">Receives the value in the metric's own unit, or NaN.</param>
    /// <returns><see langword="true"/> when the text was understood.</returns>
    public static bool TryRead(IReadOnlyList<UiUnit> units, string? text, ref int unit, out double value)
    {
        ArgumentNullException.ThrowIfNull(units);
        value = double.NaN;
        string typed = (text ?? string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal).Replace("\u00a0", string.Empty, StringComparison.Ordinal);
        int end = 0;
        while (end < typed.Length && (char.IsAsciiDigit(typed[end]) || typed[end] is '.' or ',' or '-' or '+'))
        {
            end++;
        }

        string suffix = typed[end..].ToLowerInvariant();
        int found = suffix.Length == 0 ? unit : FIND(units, suffix);
        if (found < 0
            || found >= units.Count
            || !double.TryParse(PLAIN(typed[..end]), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double amount)
            || !double.IsFinite(amount * units[found].Factor))
        {
            return false;
        }

        unit = found;
        value = amount * units[found].Factor;
        return true;
    }

    private static int FIND(IReadOnlyList<UiUnit> units, string suffix)
    {
        for (int i = 0; i < units.Count; i++)
        {
            if (string.Equals(units[i].Symbol, suffix, StringComparison.OrdinalIgnoreCase) || units[i].Aliases.Contains(suffix, StringComparer.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    // Whichever separator comes last is the decimal one, unless it can only be grouping thousands: "1,250" is how the
    // dashboard writes it, and "1.250.000" has two.
    private static string PLAIN(string number)
    {
        int comma = number.LastIndexOf(',');
        int point = number.LastIndexOf('.');
        bool decimalComma = comma > point
            && number.IndexOf(',', StringComparison.Ordinal) == comma
            && (point >= 0 || number.Length - comma - 1 != 3 || number.TrimStart('-', '+').StartsWith("0,", StringComparison.Ordinal));
        if (decimalComma)
        {
            return number.Replace(".", string.Empty, StringComparison.Ordinal).Replace(',', '.');
        }

        string grouped = number.Replace(",", string.Empty, StringComparison.Ordinal);
        return number.IndexOf('.', StringComparison.Ordinal) == point ? grouped : grouped.Replace(".", string.Empty, StringComparison.Ordinal);
    }

    private static bool ENDS(string name, string suffix) => name.EndsWith(suffix, StringComparison.Ordinal);

    private static UiUnit[] BYTES(double bytesPerUnit, string per) =>
    [
        new("B" + per, 1 / bytesPerUnit, "b"),
        new("KiB" + per, Kibi / bytesPerUnit, "k", "kb", "kib", "kb/s"),
        new("MiB" + per, Mebi / bytesPerUnit, "m", "mb", "mib", "mb/s"),
        new("GiB" + per, Mebi * Kibi / bytesPerUnit, "g", "gb", "gib", "gb/s"),
        new("TiB" + per, Mebi * Mebi / bytesPerUnit, "t", "tb", "tib", "tb/s"),
    ];

    private static UiUnit[] DURATIONS(double millisecondsPerUnit) =>
    [
        new("ms", 1 / millisecondsPerUnit),
        new("s", 1000d / millisecondsPerUnit, "sec"),
        new("min", 60_000d / millisecondsPerUnit, "m"),
        new("h", 3_600_000d / millisecondsPerUnit),
        new("d", 86_400_000d / millisecondsPerUnit),
    ];
}
