// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text;

namespace Nalix.Dashboard.Controls;

/// <summary>
/// Turns the identifiers in reports into English words.
/// </summary>
public static class UiWords
{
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

    private static readonly HashSet<string> s_unitSuffixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Ms", "Bytes", "MB", "Seconds", "Days", "Percent", "MBps", "Utc", "Us", "Secs", "Permille",
    };

    private static readonly HashSet<string> s_acronyms = new(StringComparer.OrdinalIgnoreCase)
    {
        "Os", "Cpu", "Gc", "Utc", "Id", "Ip", "Tcp", "Udp", "Ttl", "Url", "Io", "Api", "Ws", "Http", "Iocp", "Mtu", "Rtt", "Ewma", "P95", "P99",
    };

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
}
