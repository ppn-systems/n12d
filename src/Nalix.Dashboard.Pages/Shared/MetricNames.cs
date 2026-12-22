// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.Extensions.Localization;
using Nalix.Dashboard.Controls;
using Nalix.Dashboard.Controls.Localization;

namespace Nalix.Dashboard.Pages.Shared;

/// <summary>
/// Names metrics given by their path, in the words the rest of the app uses.
/// </summary>
/// <param name="texts">The page texts, with <c>Lane_*</c> and <c>Section_*</c>.</param>
/// <param name="fields">The names of report fields.</param>
public sealed class MetricNames(IStringLocalizer<Resources.Language> texts, FieldNames fields)
{
    /// <summary>Names a metric beside its section.</summary>
    /// <param name="path">The path, for example <c>Process.WorkingSetBytes</c>.</param>
    /// <returns>For example <c>Working set</c>.</returns>
    public string Short(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (texts["Lane_" + path] is { ResourceNotFound: false } lane)
        {
            return lane;
        }

        string[] parts = path.Split('.');
        return parts.Length == 1 ? fields.Of(path) : string.Join(" › ", parts.Skip(1).Select(fields.Of));
    }

    /// <summary>Names a metric on its own.</summary>
    /// <param name="path">The path.</param>
    /// <returns>For example <c>Process · Working set</c>.</returns>
    public string Full(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        int dot = path.IndexOf('.', StringComparison.Ordinal);
        if (dot < 0)
        {
            return Short(path);
        }

        string section = Section(path[..dot]);
        string name = Short(path);
        return section == name ? name : $"{section} · {name}";
    }

    /// <summary>Names a section.</summary>
    /// <param name="key">The first part of a path.</param>
    /// <returns>The name.</returns>
    public string Section(string key) => texts["Section_" + key] is { ResourceNotFound: false } name ? name : UiFormat.Humanize(key);

    /// <summary>Tells whether a metric answers a search, by its name or its path.</summary>
    /// <param name="path">The path.</param>
    /// <param name="search">What was typed.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public bool Matches(string path, string search)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.Contains(search, StringComparison.OrdinalIgnoreCase) || Full(path).Contains(search, StringComparison.OrdinalIgnoreCase);
    }
}
