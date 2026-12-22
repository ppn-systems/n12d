// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.Pages.Layout;

namespace Nalix.Dashboard.Pages.Tests;

/// <summary>
/// Tests for <see cref="NavModel"/>.
/// </summary>
public sealed class NavModelTests
{
    [Fact]
    public void EverySection_IsInExactlyOneArea()
    {
        foreach (SectionInfo section in Sections.All)
        {
            int areas = NavModel.Areas.Count(area => area.Pages.Any(page => page.Href == "section/" + section.Slug));
            Assert.Equal(1, areas);
        }
    }

    [Fact]
    public void Resolve_FindsThePageAndItsArea()
    {
        Assert.Equal("Nav_Overview", NavModel.AreaOf(NavModel.Resolve(""))?.LabelKey);
        Assert.Equal("Nav_Network", NavModel.AreaOf(NavModel.Resolve("section/dispatch"))?.LabelKey);
        Assert.Equal("Nav_Runtime", NavModel.AreaOf(NavModel.Resolve("metric?p=Process.CpuPercent"))?.LabelKey);
        Assert.True(NavModel.AreaOf(NavModel.Resolve("settings")) is null, "settings belongs to no area");
        Assert.True(NavModel.Resolve("nowhere") is null, "unknown addresses have no page");
    }
}
