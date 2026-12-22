// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Collections;
using System.Reflection;
using System.Resources;

namespace Nalix.Dashboard.Controls.Localization;

/// <summary>
/// Reads the texts of one resx file from the assembly it was compiled into.
/// </summary>
/// <remarks>
/// The languages are embedded side by side (<c>WithCulture="false"</c> in the project file) and not as satellite
/// assemblies: Blazor loads satellites only for the culture it starts with, and a reload to change the language
/// would drop the samples kept so far.
/// </remarks>
public static class ResxTexts
{
    /// <summary>Reads every text.</summary>
    /// <param name="assembly">The assembly.</param>
    /// <param name="name">The full name without <c>.resources</c>, for example <c>My.App.Resources.Language.vi</c>.</param>
    /// <returns>The texts by key; empty when there is no such file.</returns>
    public static IReadOnlyDictionary<string, string> Read(Assembly assembly, string name)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        Dictionary<string, string> texts = new(StringComparer.Ordinal);
        if (assembly.GetManifestResourceStream(name + ".resources") is { } stream)
        {
            using ResourceReader reader = new(stream);
            foreach (DictionaryEntry entry in reader)
            {
                texts[(string)entry.Key] = entry.Value as string ?? string.Empty;
            }
        }

        return texts;
    }
}
