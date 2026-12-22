// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using System.Text;

namespace Nalix.Dashboard.Controls;

/// <summary>
/// Formats report values for display. Output is culture-invariant; non-finite numbers render as an em dash.
/// </summary>
public static class UiFormat
{
    /// <summary>The placeholder for missing or non-finite values.</summary>
    public const string Dash = "—";

    private const double Kibi = 1024d;
    private const double MillisecondsPerMinute = 60000d;
    private const double MillisecondsPerHour = 3600000d;
    private const double MillisecondsPerDay = 86400000d;

    // Keep one day of margin so that local-time conversion never leaves the DateTimeOffset range.
    private const long MinUnixMilliseconds = -62135596800000L + 86400000L;
    private const long MaxUnixMilliseconds = 253402300799999L - 86400000L;

    // 2000-01-01T00:00:00 as DateTime ticks.
    private const double MinDateTicks = 630822816000000000d;

    private static readonly string[] s_byteUnits = ["B", "KiB", "MiB", "GiB", "TiB"];

    /// <summary>Formats a number: integers with thousands separators, other values up to two decimals.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The formatted text, or an em dash for NaN or infinity.</returns>
    public static string Number(double value)
    {
        if (!double.IsFinite(value))
        {
            return Dash;
        }

        double rounded = Math.Round(value);
        if (Math.Abs(value - rounded) < 1e-9)
        {
            if (Math.Abs(rounded) < 1e15)
            {
                return Grouped((long)rounded);
            }

            return NoNegativeZero(rounded).ToString("#,0", CultureInfo.InvariantCulture);
        }

        return value.ToString("#,0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>Formats a byte count with binary units (B, KiB, MiB, GiB, TiB).</summary>
    /// <param name="value">The number of bytes.</param>
    /// <returns>The formatted text, for example <c>1.5 MiB</c>.</returns>
    public static string Bytes(double value)
    {
        if (!double.IsFinite(value))
        {
            return Dash;
        }

        double magnitude = Math.Abs(value);
        int unit = 0;
        while (magnitude >= Kibi && unit < s_byteUnits.Length - 1)
        {
            magnitude /= Kibi;
            unit++;
        }

        double signed = value < 0 ? -magnitude : magnitude;
        if (unit == 0)
        {
            return NoNegativeZero(Math.Round(signed)).ToString("#,0", CultureInfo.InvariantCulture) + " B";
        }

        return signed.ToString("0.0", CultureInfo.InvariantCulture) + " " + s_byteUnits[unit];
    }

    /// <summary>Formats a duration given in milliseconds.</summary>
    /// <param name="milliseconds">The duration in milliseconds.</param>
    /// <returns>For example <c>0.42 ms</c>, <c>12 ms</c>, <c>1.2 s</c>, <c>3m 4s</c>, <c>2h 5m</c> or <c>3d 4h</c>.</returns>
    public static string Duration(double milliseconds)
    {
        if (!double.IsFinite(milliseconds))
        {
            return Dash;
        }

        if (milliseconds < 0)
        {
            return "-" + Duration(-milliseconds);
        }

        if (milliseconds < 1)
        {
            return milliseconds.ToString("0.00", CultureInfo.InvariantCulture) + " ms";
        }

        double roundedMilliseconds = Math.Round(milliseconds);
        if (roundedMilliseconds < 1000)
        {
            return roundedMilliseconds.ToString("0", CultureInfo.InvariantCulture) + " ms";
        }

        if (milliseconds < MillisecondsPerMinute)
        {
            return (milliseconds / 1000d).ToString("0.0", CultureInfo.InvariantCulture) + " s";
        }

        long totalSeconds = (long)Math.Round(milliseconds / 1000d);
        if (milliseconds < MillisecondsPerHour)
        {
            return Integer(totalSeconds / 60) + "m " + Integer(totalSeconds % 60) + "s";
        }

        if (milliseconds < MillisecondsPerDay)
        {
            return Integer(totalSeconds / 3600) + "h " + Integer(totalSeconds % 3600 / 60) + "m";
        }

        return Integer(totalSeconds / 86400) + "d " + Integer(totalSeconds % 86400 / 3600) + "h";
    }

    /// <summary>Formats a value that is already a percentage.</summary>
    /// <param name="value">The percentage, for example <c>12.3</c>.</param>
    /// <returns>For example <c>12.3%</c>.</returns>
    public static string Percent(double value)
    {
        if (!double.IsFinite(value))
        {
            return Dash;
        }

        return value.ToString("0.0", CultureInfo.InvariantCulture) + "%";
    }

    /// <summary>Formats the share of a total, for example of failed attempts; a small one never reads as none.</summary>
    /// <param name="percent">The percentage.</param>
    /// <returns>For example <c>81%</c>, <c>2.4%</c> or <c>&lt; 0.1%</c>.</returns>
    public static string Share(double percent) => percent switch
    {
        > 0 and < 0.1 => "< 0.1%",
        >= 10 => percent.ToString("0", CultureInfo.InvariantCulture) + "%",
        _ => Percent(percent),
    };

    /// <summary>Formats a per-second rate.</summary>
    /// <param name="perSecond">The rate.</param>
    /// <returns>For example <c>1,250/s</c>.</returns>
    public static string Rate(double perSecond)
    {
        if (!double.IsFinite(perSecond))
        {
            return Dash;
        }

        return Compact(perSecond) + "/s";
    }

    /// <summary>Formats a measured average, where digits after the first few mean nothing: fewer decimals for larger values.</summary>
    /// <param name="value">The value.</param>
    /// <returns>For example <c>0.42</c>, <c>18.3</c> or <c>1,250</c>.</returns>
    public static string Compact(double value) => Number(Math.Round(value, Math.Abs(value) switch { >= 100 => 0, >= 10 => 1, _ => 2 }));

    /// <summary>Formats a value using the unit implied by its metric name.</summary>
    /// <param name="name">The metric name, for example <c>TotalBytesSent</c> or <c>LatencyMs</c>.</param>
    /// <param name="value">The value.</param>
    /// <returns>The formatted text.</returns>
    public static string Auto(string name, double value)
    {
        if (name.EndsWith("BytesPerSecond", StringComparison.Ordinal))
        {
            return double.IsFinite(value) ? Bytes(value) + "/s" : Dash;
        }

        if (name.EndsWith("MBps", StringComparison.Ordinal))
        {
            return double.IsFinite(value) ? Bytes(value * Kibi * Kibi) + "/s" : Dash;
        }

        if (IsByteCount(name))
        {
            return Bytes(value);
        }

        if (name.EndsWith("MB", StringComparison.Ordinal))
        {
            return Bytes(value * Kibi * Kibi);
        }

        if (name.EndsWith("Ms", StringComparison.Ordinal))
        {
            return Duration(value);
        }

        if (name.EndsWith("Us", StringComparison.Ordinal))
        {
            return Duration(value / 1000d);
        }

        if (name.EndsWith("Seconds", StringComparison.Ordinal) || name.EndsWith("Secs", StringComparison.Ordinal))
        {
            return Duration(value * 1000d);
        }

        if (name.EndsWith("Days", StringComparison.Ordinal))
        {
            return Duration(value * MillisecondsPerDay);
        }

        if (name.Contains("Percent", StringComparison.Ordinal) || name.EndsWith("HitRate", StringComparison.Ordinal) || name.EndsWith("RejectionRate", StringComparison.Ordinal) || name.EndsWith("CpuThreshold", StringComparison.Ordinal))
        {
            return Percent(value);
        }

        if (name.EndsWith("Permille", StringComparison.Ordinal))
        {
            return Percent(value / 10d);
        }

        if (IsPerSecond(name))
        {
            return Rate(value);
        }

        // Identifiers, not quantities: no thousands separator.
        if (double.IsFinite(value) && name.EndsWith("Port", StringComparison.Ordinal))
        {
            return value.ToString("0", CultureInfo.InvariantCulture);
        }

        // DateTime ticks are a point in time; small tick counts stay plain numbers.
        if (name.EndsWith("Ticks", StringComparison.Ordinal) && value >= MinDateTicks && value < DateTime.MaxValue.Ticks)
        {
            return Timestamp(new DateTimeOffset((long)value, TimeSpan.Zero));
        }

        return Number(value);
    }

    /// <summary>Tells whether a metric is a byte quantity, so that a chart can use binary axis steps.</summary>
    /// <param name="name">The metric name, for example <c>WorkingSetBytes</c>.</param>
    /// <returns><see langword="true"/> for byte counts and byte rates.</returns>
    public static bool IsBytes(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return IsByteCount(name)
            || name.EndsWith("BytesPerSecond", StringComparison.Ordinal)
            || name.EndsWith("MB", StringComparison.Ordinal)
            || name.EndsWith("MBps", StringComparison.Ordinal);
    }

    /// <summary>
    /// Formats report text: ISO 8601 timestamps become local <c>yyyy-MM-dd HH:mm:ss</c>, or a dash when they mean "never",
    /// and .NET time spans such as <c>00:05:00</c> become durations. Anything else is unchanged.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The display text.</returns>
    public static string Text(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return Dash;
        }

        if (text.Length >= 20 && text[4] == '-' && text[10] == 'T'
            && (TryReadUtc(text, out DateTimeOffset at) || DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out at)))
        {
            return at.Year is > 1 and < 9999 ? Timestamp(at) : Dash;
        }

        return text.Length >= 8 && text.Contains(':', StringComparison.Ordinal) && TimeSpan.TryParseExact(text, "c", CultureInfo.InvariantCulture, out TimeSpan span)
            ? Duration(span.TotalMilliseconds)
            : text;
    }

    /// <summary>Formats a Unix millisecond timestamp as local time <c>HH:mm:ss</c>.</summary>
    /// <param name="unixMilliseconds">The timestamp.</param>
    /// <returns>The local time, or an em dash when out of range.</returns>
    public static string Time(long unixMilliseconds)
    {
        if (unixMilliseconds < MinUnixMilliseconds || unixMilliseconds > MaxUnixMilliseconds)
        {
            return Dash;
        }

        return DateTimeOffset.FromUnixTimeMilliseconds(unixMilliseconds)
            .ToLocalTime()
            .ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    }

    /// <summary>Formats a time on a chart or in a range, with its date unless everything in the range is today.</summary>
    /// <param name="unixMilliseconds">The timestamp.</param>
    /// <param name="from">The start of the range it is read in.</param>
    /// <param name="to">The end of the range.</param>
    /// <returns><c>HH:mm:ss</c>, or <c>yyyy-MM-dd HH:mm</c> with seconds only in a short range.</returns>
    public static string Moment(long unixMilliseconds, long from, long to)
    {
        string time = Time(unixMilliseconds);
        if (time == Dash)
        {
            return Dash;
        }

        DateTime today = DateTime.Today;
        if (Local(Math.Min(from, unixMilliseconds)).Date == today && Local(Math.Max(to, unixMilliseconds)).Date == today)
        {
            return time;
        }

        return Local(unixMilliseconds).ToString(to - from > MillisecondsPerHour ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Turns a metric or property name into readable words: <c>TotalBytesSent</c> becomes
    /// <c>Total bytes sent</c>, <c>IPAddress</c> becomes <c>IP address</c>, <c>max_depth</c> becomes <c>Max depth</c>.
    /// </summary>
    /// <param name="name">The identifier.</param>
    /// <returns>The readable label.</returns>
    public static string Humanize(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return string.Empty;
        }

        // Transport names arrive as enum constants, which the word splitter would leave shouting.
        if (s_names.TryGetValue(name, out string? known))
        {
            return known;
        }

        StringBuilder spaced = new(name.Length + 8);
        for (int i = 0; i < name.Length; i++)
        {
            char current = name[i];
            if (current == '_' || current == '-')
            {
                spaced.Append(' ');
                continue;
            }

            if (i > 0 && char.IsUpper(current))
            {
                char previous = name[i - 1];
                bool nextIsLower = i + 1 < name.Length && char.IsLower(name[i + 1]);
                if (char.IsLower(previous) || char.IsDigit(previous) || (char.IsUpper(previous) && nextIsLower))
                {
                    spaced.Append(' ');
                }
            }

            spaced.Append(current);
        }

        string[] words = spaced.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);

        // The unit suffix is dropped because Auto() already renders it with the value ("Uptime" → "20.6 s",
        // not "Uptime ms" → "20.6 s").
        int count = words.Length;
        if (count > 1 && s_unitSuffixes.Contains(words[count - 1]))
        {
            count--;
        }

        StringBuilder result = new(spaced.Length);
        for (int w = 0; w < count; w++)
        {
            if (w > 0)
            {
                result.Append(' ');
            }

            string word = words[w];
            result.Append(IsAcronym(word) ? word : s_acronyms.Contains(word) ? word.ToUpperInvariant() : word.ToLowerInvariant());
        }

        if (result.Length > 0)
        {
            result[0] = char.ToUpperInvariant(result[0]);
        }

        return result.ToString();
    }

    private static readonly Dictionary<string, string> s_names = new(StringComparer.Ordinal)
    {
        ["WEBSOCKET"] = "WebSocket",
        ["WebSocket"] = "WebSocket",
        ["DATAGRAM"] = "Datagram",
        ["UtcNow"] = "Server time", // shown in local time, like every timestamp
        ["LastHealthCheckTicks"] = "Last health check",
        ["Throughput"] = "Average gets", // of an object pool, since the server started
        ["CreationRate"] = "Average creation",
        ["ThroughputMBps"] = "Average throughput",
        ["TotalPackets"] = "Queued packets",
        ["EWMARate"] = "Recent rate",
        ["AverageTimeMs"] = "Average time since start",
    };

    // Averages per second whose names do not say so.
    private static readonly HashSet<string> s_perSecond = new(StringComparer.Ordinal) { "Throughput", "CreationRate", "EWMARate" };

    private static readonly HashSet<string> s_unitSuffixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Ms", "Bytes", "MB", "Seconds", "Days", "Percent", "MBps", "Utc", "Us", "Secs", "Permille",
    };

    private static readonly HashSet<string> s_acronyms = new(StringComparer.OrdinalIgnoreCase)
    {
        "Os", "Cpu", "Gc", "Utc", "Id", "Ip", "Tcp", "Udp", "Ttl", "Url", "Io", "Api", "Ws", "Http", "Iocp", "Mtu", "Rtt", "Ewma", "P95", "P99",
    };

    private static bool IsAcronym(string word)
    {
        if (word.Length < 2)
        {
            return false;
        }

        for (int i = 0; i < word.Length; i++)
        {
            if (!char.IsUpper(word[i]) && !char.IsDigit(word[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static DateTime Local(long unixMilliseconds)
        => DateTimeOffset.FromUnixTimeMilliseconds(Math.Clamp(unixMilliseconds, MinUnixMilliseconds, MaxUnixMilliseconds)).ToLocalTime().DateTime;

    // "ManagedHeapBytes", and also "TotalBytesSent" and "BytesReceived".
    internal static bool IsByteCount(string name)
        => name.Contains("Bytes", StringComparison.Ordinal) && !name.EndsWith("PerSecond", StringComparison.Ordinal);

    internal static bool IsPerSecond(string name) => name.EndsWith("PerSecond", StringComparison.Ordinal) || s_perSecond.Contains(name);

    private static string Timestamp(DateTimeOffset at)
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

    // Tables format hundreds of whole numbers and times per sample. Written by hand, that costs a fraction of ToString
    // with a format in the WASM interpreter.
    private static string Grouped(long value)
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

    // Reads the UTC times servers write, "2026-01-31T08:05:09.1234567Z" or with "+00:00". Anything else is left to the parser.
    private static bool TryReadUtc(string text, out DateTimeOffset at)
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

    private static double NoNegativeZero(double value) => value == 0 ? 0 : value;

    private static string Integer(long value) => value.ToString(CultureInfo.InvariantCulture);
}
