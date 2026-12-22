// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Nalix.Dashboard.Controls.Localization;

/// <summary>
/// <see cref="IStringLocalizer{T}"/> over the resx files named after <typeparamref name="T"/>, in the language of
/// <see cref="UiLanguage"/>.
/// </summary>
/// <typeparam name="T">The marker class beside the resx files.</typeparam>
/// <param name="language">The current language.</param>
public sealed class ResxStringLocalizer<T>(UiLanguage language) : IStringLocalizer<T>
{
    private static readonly IReadOnlyDictionary<string, string> s_neutral = ResxTexts.Read(typeof(T).Assembly, typeof(T).FullName!);

    private IReadOnlyDictionary<string, string> _texts = s_neutral;
    private string _loaded = UiLanguage.Default;

    /// <inheritdoc/>
    public LocalizedString this[string name] => FIND(name) is { } text
        ? new LocalizedString(name, text)
        : new LocalizedString(name, name, resourceNotFound: true);

    /// <inheritdoc/>
    public LocalizedString this[string name, params object[] arguments] => FIND(name) is { } format
        ? new LocalizedString(name, string.Format(CultureInfo.InvariantCulture, format, arguments))
        : new LocalizedString(name, name, resourceNotFound: true);

    /// <inheritdoc/>
    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
        => (includeParentCultures ? s_neutral.Keys : TEXTS().Keys).Select(key => this[key]);

    private string? FIND(string name) => TEXTS().TryGetValue(name, out string? text) || s_neutral.TryGetValue(name, out text) ? text : null;

    private IReadOnlyDictionary<string, string> TEXTS()
    {
        if (_loaded != language.Code)
        {
            _loaded = language.Code;
            _texts = _loaded == UiLanguage.Default ? s_neutral : ResxTexts.Read(typeof(T).Assembly, $"{typeof(T).FullName}.{_loaded}");
        }

        return _texts;
    }
}
