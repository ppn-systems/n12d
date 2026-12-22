// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Controls.Localization;
using Nalix.Dashboard.Pages.Shared;
using PageTexts = Nalix.Dashboard.Pages.Resources.Language;

namespace Nalix.Dashboard.Pages.Tests;

/// <summary>
/// Tests for MetricNames.
/// </summary>
public sealed class MetricNamesTests
{
    [Theory]
    [InlineData("Process.WorkingSetBytes", "Process · Working set")]
    [InlineData("Connections.TotalConnections", "Connections")]
    [InlineData("Dispatch.Handlers.Login.SomethingNew", "Dispatch · Handlers › Login › Something new")]
    public void Full_SaysSectionAndName(string path, string expected) => Assert.Equal(expected, NAMES(new UiLanguage()).Full(path));

    [Fact]
    public void Matches_FindsByNameAndByPath()
    {
        MetricNames names = NAMES(new UiLanguage());
        Assert.True(names.Matches("Process.WorkingSetBytes", "working s"));
        Assert.True(names.Matches("Process.WorkingSetBytes", "workingset"));
        Assert.False(names.Matches("Process.WorkingSetBytes", "cpu"));
    }

    private static MetricNames NAMES(UiLanguage language) => new(new ResxStringLocalizer<PageTexts>(language), new FieldNames(language));
}
