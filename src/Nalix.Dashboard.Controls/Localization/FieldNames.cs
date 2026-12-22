// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Controls.Localization;

/// <summary>
/// Names the fields of a report. The server decides which fields there are, so a field without a translation is
/// still readable: its identifier is split into words.
/// </summary>
/// <param name="language">The current language.</param>
public sealed class FieldNames(UiLanguage language)
{
    private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);
    private IReadOnlyDictionary<string, string> _texts = new Dictionary<string, string>();
    private string? _loaded;

    /// <summary>Names a field.</summary>
    /// <param name="field">The identifier, for example <c>TotalBytesSent</c>.</param>
    /// <returns>The name in the current language.</returns>
    public string Of(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (_loaded != language.Code)
        {
            _loaded = language.Code;
            _names.Clear();
            _texts = ResxTexts.Read(typeof(FieldNames).Assembly, "Nalix.Dashboard.Controls.Resources.Fields." + _loaded);
        }

        if (!_names.TryGetValue(field, out string? name))
        {
            _names[field] = name = _texts.TryGetValue(field, out string? text) ? text : UiFormat.Humanize(field);
        }

        return name;
    }
}
