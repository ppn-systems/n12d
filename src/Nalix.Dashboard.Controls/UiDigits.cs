// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Controls;

/// <summary>
/// Reads and writes whole numbers and times digit by digit.
/// </summary>
/// <remarks>
/// Tables format hundreds of them per sample. Written by hand, that costs a fraction of <c>ToString</c> with a format in
/// the WASM interpreter.
/// </remarks>
internal static class UiDigits
{
    /// <summary>Writes a time as local <c>yyyy-MM-dd HH:mm:ss</c>.</summary>
    /// <param name="at">The time.</param>
    /// <returns>The text.</returns>
    public static string Timestamp(DateTimeOffset at)
    {
        DateTime local = at.LocalDateTime;
        Span<char> text = stackalloc char[19];
        "0000-00-00 00:00:00".CopyTo(text);
        Put(text, 0, local.Year / 100);
        Put(text, 2, local.Year % 100);
        Put(text, 5, local.Month);
        Put(text, 8, local.Day);
        Put(text, 11, local.Hour);
        Put(text, 14, local.Minute);
        Put(text, 17, local.Second);
        return new string(text);
    }

    /// <summary>Writes a whole number with thousands separators.</summary>
    /// <param name="value">The number.</param>
    /// <returns>For example <c>-12,345</c>.</returns>
    public static string Whole(long value)
    {
        Span<char> text = stackalloc char[24];
        int start = text.Length;
        long rest = Math.Abs(value);
        int digits = 0;
        do
        {
            if (digits > 0 && digits % 3 == 0)
            {
                text[--start] = ',';
            }

            (rest, long digit) = Math.DivRem(rest, 10);
            text[--start] = (char)('0' + digit);
            digits++;
        }
        while (rest > 0);

        if (value < 0)
        {
            text[--start] = '-';
        }

        return new string(text[start..]);
    }

    /// <summary>Reads the UTC times servers write, <c>2026-01-31T08:05:09.1234567Z</c> or with <c>+00:00</c>.</summary>
    /// <param name="text">The text, at least 19 characters.</param>
    /// <param name="at">Receives the time, without the fraction of a second.</param>
    /// <returns><see langword="false"/> for anything else, which is left to the general parser.</returns>
    public static bool TryReadUtc(string text, out DateTimeOffset at)
    {
        at = default;
        int end = text.EndsWith('Z') ? text.Length - 1 : text.EndsWith("+00:00", StringComparison.Ordinal) ? text.Length - 6 : 0;
        if (end < 19 || text[4] != '-' || text[7] != '-' || text[10] != 'T' || text[13] != ':' || text[16] != ':' || (end > 19 && text[19] != '.'))
        {
            return false;
        }

        for (int i = 20; i < end; i++)
        {
            if (!char.IsAsciiDigit(text[i]))
            {
                return false;
            }
        }

        int year = (Digits(text, 0) * 100) + Digits(text, 2);
        int month = Digits(text, 5);
        int day = Digits(text, 8);
        int hour = Digits(text, 11);
        int minute = Digits(text, 14);
        int second = Digits(text, 17);
        if (year < 1 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month) || hour is < 0 or > 23 || minute is < 0 or > 59 || second is < 0 or > 59)
        {
            return false;
        }

        at = new DateTimeOffset(year, month, day, hour, minute, second, TimeSpan.Zero);
        return true;
    }

    private static int Digits(string text, int start)
    {
        int tens = text[start] - '0';
        int ones = text[start + 1] - '0';
        return tens is < 0 or > 9 || ones is < 0 or > 9 ? -10_000 : (tens * 10) + ones;
    }

    private static void Put(Span<char> text, int start, int value)
    {
        text[start] = (char)('0' + (value / 10));
        text[start + 1] = (char)('0' + (value % 10));
    }
}
