// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Buffers;

namespace Nalix.Dashboard.Infrastructure.Export;

/// <summary>
/// Writes text into CSV cells.
/// </summary>
internal static class CsvCell
{
    private static readonly SearchValues<char> s_special = SearchValues.Create(",\"\n\r");

    /// <summary>Quotes a text where CSV needs it and keeps a spreadsheet from running it as a formula.</summary>
    /// <param name="text">The text. Numbers are written without this, so a negative one stays a number.</param>
    /// <returns>The cell.</returns>
    public static string Of(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string safe = text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + text : text;
        return safe.AsSpan().IndexOfAny(s_special) < 0 ? safe : "\"" + safe.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
