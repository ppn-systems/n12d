// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Pages.Layout;

/// <summary>One page.</summary>
/// <param name="LabelKey">The text key of the label.</param>
/// <param name="Href">The relative URL.</param>
/// <param name="Icon">The <c>UiIcon</c> name.</param>
public sealed record NavPage(string LabelKey, string Href, string Icon);

/// <summary>An area of the dashboard: one tab, holding the pages about one subject.</summary>
/// <param name="LabelKey">The text key of the tab label.</param>
/// <param name="Icon">The <c>UiIcon</c> name.</param>
/// <param name="Pages">The pages; the first one is where the tab leads at first.</param>
public sealed record NavArea(string LabelKey, string Icon, IReadOnlyList<NavPage> Pages);

/// <summary>
/// The navigation map: five areas, few enough for a phone's tab bar, each with its pages beside each other.
/// </summary>
public static class NavModel
{
    /// <summary>Gets the area that holds the recordings, which is marked while recording.</summary>
    public static NavArea Analysis { get; } = new("Nav_Analysis", "diagnostics",
    [
        new("Nav_History", "history", "clock"),
        new("Nav_Diagnostics", "diagnostics", "diagnostics"),
        new("Nav_Recordings", "recordings", "recordings"),
        new("Nav_Log", "log", "log"),
    ]);

    /// <summary>Gets the settings page, which belongs to no area.</summary>
    public static NavPage Settings { get; } = new("Nav_Settings", "settings", "settings");

    /// <summary>Gets the areas in display order.</summary>
    public static IReadOnlyList<NavArea> Areas { get; } =
    [
        new("Nav_Overview", "overview", [new("Nav_Overview", "", "overview")]),
        new("Nav_Runtime", "process", PAGES(Sections.Process, Sections.Tasks, Sections.Buffers, Sections.ObjectPools, Sections.Instances)),
        new("Nav_Network", "connections", PAGES(Sections.Connections, Sections.Sessions, Sections.Dispatch, Sections.Listeners, Sections.Protocols)),
        new("Nav_Protection", "connection-guard", PAGES(Sections.ConnectionGuard, Sections.ConcurrencyGate, Sections.PolicyRateLimiter, Sections.TokenBucketLimiter)),
        Analysis,
    ];

    /// <summary>Finds the area a page belongs to.</summary>
    /// <param name="page">The page.</param>
    /// <returns>The area, or <see langword="null"/>.</returns>
    public static NavArea? AreaOf(NavPage? page) => page is null ? null : Areas.FirstOrDefault(area => area.Pages.Contains(page));

    /// <summary>
    /// Finds the page for a relative URL (no leading slash, query allowed).
    /// </summary>
    /// <param name="relative">The URL relative to the app base.</param>
    /// <returns>The page, or <see langword="null"/> when the URL is not in the map.</returns>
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

        return Areas.SelectMany(static area => area.Pages).Append(Settings)
            .FirstOrDefault(page => string.Equals(page.Href, path, StringComparison.OrdinalIgnoreCase));
    }

    private static NavPage[] PAGES(params SectionInfo[] sections)
    {
        NavPage[] pages = new NavPage[sections.Length];
        for (int i = 0; i < sections.Length; i++)
        {
            pages[i] = new NavPage("Section_" + sections[i].Key, "section/" + sections[i].Slug, sections[i].Slug);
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
