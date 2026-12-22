// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text;

namespace Nalix.Dashboard.Controls.Tables;

/// <summary>
/// Splits a full .NET type name into the part people read and its namespace.
/// </summary>
internal static class UiTypeName
{
    /// <summary>
    /// Splits <c>Game.Net.Pool`1[[Game.Net.Packet, Game, Version=…]]</c> into <c>Pool&lt;Packet&gt;</c> and <c>Game.Net</c>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="name">Receives the short name.</param>
    /// <param name="scope">Receives the namespace.</param>
    /// <returns><see langword="false"/> when the text is not a type name with a namespace.</returns>
    public static bool TrySplit(string text, out string name, out string scope)
    {
        ArgumentNullException.ThrowIfNull(text);
        name = string.Empty;
        scope = string.Empty;
        ReadOnlySpan<char> own = OWN_PART(text);
        int dot = LAST_DOT(own);
        if (dot <= 0 || !(char.IsAsciiLetter(own[0]) || own[0] == '_') || dot + 1 >= own.Length || !char.IsAsciiLetterUpper(own[dot + 1]))
        {
            return false;
        }

        foreach (char c in own)
        {
            if (!char.IsLetterOrDigit(c) && c is not ('.' or '_' or '`' or '+' or '<' or '>'))
            {
                return false;
            }
        }

        StringBuilder result = new();
        int position = 0;
        READ(text, ref position, result);
        name = result.ToString();
        scope = own[..dot].ToString();
        return true;
    }

    private static ReadOnlySpan<char> OWN_PART(ReadOnlySpan<char> text)
    {
        int end = text.IndexOfAny('[', ',', ']');
        return end < 0 ? text : text[..end];
    }

    private static int LAST_DOT(ReadOnlySpan<char> own)
    {
        int generic = own.IndexOf('<');
        return (generic < 0 ? own : own[..generic]).LastIndexOf('.');
    }

    private static void READ(ReadOnlySpan<char> text, ref int position, StringBuilder result)
    {
        ReadOnlySpan<char> own = OWN_PART(text[position..]);
        position += own.Length;
        ReadOnlySpan<char> name = own[(LAST_DOT(own) + 1)..];
        for (int i = 0; i < name.Length; i++)
        {
            if (name[i] == '`')
            {
                while (i + 1 < name.Length && char.IsAsciiDigit(name[i + 1]))
                {
                    i++;
                }
            }
            else
            {
                _ = result.Append(name[i] == '+' ? '.' : name[i]);
            }
        }

        if (text[position..].StartsWith("[["))
        {
            _ = result.Append('<');
            do
            {
                position += 2;
                READ(text, ref position, result);

                // The assembly of an argument follows its name, up to the closing bracket.
                int close = text[position..].IndexOf(']');
                position = close < 0 ? text.Length : position + close + 1;
                if (text[position..].StartsWith(",["))
                {
                    _ = result.Append(", ");
                    continue;
                }

                break;
            }
            while (true);

            position = Math.Min(position + 1, text.Length);
            _ = result.Append('>');
        }

        while (position < text.Length && text[position] == '[')
        {
            int close = text[position..].IndexOf(']');
            int end = close < 0 ? text.Length : position + close + 1;
            _ = result.Append(text[position..end]);
            position = end;
        }
    }
}
