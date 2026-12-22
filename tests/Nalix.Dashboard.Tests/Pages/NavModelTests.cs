// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.Pages.Layout;
using Nalix.Dashboard.Tests.TestSupport;

namespace Nalix.Dashboard.Tests.Pages;

/// <summary>
/// Tests for <see cref="NavModel"/>.
/// </summary>
public sealed class NavModelTests
{
    [Test]
    public void EverySection_IsInExactlyOneArea()
    {
        foreach (SectionInfo section in Sections.All)
        {
            int areas = NavModel.Areas.Count(area => area.Pages.Any(page => page.Href == "section/" + section.Slug));
            Check.Equal(1, areas);
        }
    }

    [Test]
    public void Resolve_FindsThePageAndItsArea()
    {
        Check.Equal("Overview", NavModel.AreaOf(NavModel.Resolve(""))?.Label);
        Check.Equal("Network", NavModel.AreaOf(NavModel.Resolve("section/dispatch"))?.Label);
        Check.Equal("Runtime", NavModel.AreaOf(NavModel.Resolve("metric?p=Process.CpuPercent"))?.Label);
        Check.True(NavModel.AreaOf(NavModel.Resolve("settings")) is null, "settings belongs to no area");
        Check.True(NavModel.Resolve("nowhere") is null, "unknown addresses have no page");
    }
}
