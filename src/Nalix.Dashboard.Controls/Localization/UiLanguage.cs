// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Controls.Localization;

/// <summary>
/// The language of the interface. One instance per app; whoever changes it re-renders what is on screen.
/// </summary>
/// <remarks>
/// Only words change. Numbers, times and dates look the same in every language, so that a value copied from the
/// dashboard matches the server's own reports and exports.
/// </remarks>
public sealed class UiLanguage
{
    /// <summary>The language used until another one is chosen, and for texts a language lacks.</summary>
    public const string Default = "en";

    /// <summary>Gets the languages, code to own name.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> Supported { get; } =
    [
        new(Default, "English"),
        new("vi", "Tiếng Việt"),
    ];

    /// <summary>Gets the current language code.</summary>
    public string Code { get; private set; } = Default;

    /// <summary>Changes the language. An unknown code falls back to <see cref="Default"/>.</summary>
    /// <param name="code">The language code.</param>
    /// <returns><see langword="true"/> when the language is now a different one.</returns>
    public bool Set(string? code)
    {
        string next = Supported.Any(language => language.Key == code) ? code! : Default;
        bool changed = next != Code;
        Code = next;
        return changed;
    }
}
