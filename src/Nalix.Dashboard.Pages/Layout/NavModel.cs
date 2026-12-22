// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Pages.Layout;

/// <summary>One destination in the rail.</summary>
/// <param name="Label">The label and page title.</param>
/// <param name="Href">The relative URL.</param>
/// <param name="Icon">The <c>UiIcon</c> name.</param>
public sealed record NavPage(string Label, string Href, string Icon);

/// <summary>A labelled group of destinations.</summary>
/// <param name="Label">The heading, or <see langword="null"/> for none.</param>
/// <param name="Pages">The destinations.</param>
public sealed record NavGroup(string? Label, IReadOnlyList<NavPage> Pages);

/// <summary>
/// The navigation map: every page is one click away in the rail, grouped by what it is about.
/// </summary>
public static class NavModel
{
    /// <summary>Gets the recordings page, which the rail marks while recording.</summary>
    public static NavPage Recordings { get; } = new("Recordings", "recordings", "recordings");

    /// <summary>Gets the settings page, pinned to the bottom of the rail.</summary>
    public static NavPage Settings { get; } = new("Settings", "settings", "settings");

    /// <summary>Gets the groups in display order.</summary>
    public static IReadOnlyList<NavGroup> Groups { get; } =
    [
        new(null, [new("Overview", "", "overview")]),
        new("Runtime", PAGES(Sections.Process, Sections.Tasks, Sections.Buffers, Sections.ObjectPools, Sections.Instances)),
        new("Network", PAGES(Sections.Connections, Sections.Sessions, Sections.Dispatch, Sections.Listeners, Sections.Protocols)),
        new("Protection", PAGES(Sections.ConnectionGuard, Sections.ConcurrencyGate, Sections.PolicyRateLimiter, Sections.TokenBucketLimiter)),
        new("Analysis",
        [
            new("History", "history", "clock"),
            new("Diagnostics", "diagnostics", "diagnostics"),
            Recordings,
            new("Event log", "log", "log"),
        ]),
    ];

    /// <summary>
    /// Finds the page for a relative URL (no leading slash, query allowed).
    /// </summary>
    /// <param name="relative">The URL relative to the app base.</param>
    /// <returns>The page, or <see langword="null"/> when the URL is not in the rail.</returns>
    public static NavPage? Resolve(string relative)
    {
        string path = relative;
        int query = path.IndexOf('?', StringComparison.Ordinal);
        if (query >= 0)
        {
            path = path[..query];
        }

        path = path.Trim('/');

        // The metric explorer belongs to the section its metric comes from.
        if (path == "metric" && query >= 0)
        {
            path = SECTION_OF_QUERY(relative[(query + 1)..]) ?? path;
        }

        return Groups.SelectMany(static g => g.Pages).Append(Settings)
            .FirstOrDefault(page => string.Equals(page.Href, path, StringComparison.OrdinalIgnoreCase));
    }

    private static NavPage[] PAGES(params SectionInfo[] sections)
    {
        NavPage[] pages = new NavPage[sections.Length];
        for (int i = 0; i < sections.Length; i++)
        {
            pages[i] = new NavPage(sections[i].Title, "section/" + sections[i].Slug, sections[i].Slug);
        }

        return pages;
    }

    // "p=Process.WorkingSetBytes" → "section/process"
    private static string? SECTION_OF_QUERY(string query)
    {
        foreach (string pair in query.Split('&'))
        {
            if (!pair.StartsWith("p=", StringComparison.Ordinal))
            {
                continue;
            }

            string metric = Uri.UnescapeDataString(pair[2..]);
            int end = metric.IndexOfAny(['.', '[']);
            string key = end < 0 ? metric : metric[..end];
            foreach (SectionInfo section in Sections.All)
            {
                if (string.Equals(section.Key, key, StringComparison.Ordinal))
                {
                    return "section/" + section.Slug;
                }
            }
        }

        return null;
    }
}
