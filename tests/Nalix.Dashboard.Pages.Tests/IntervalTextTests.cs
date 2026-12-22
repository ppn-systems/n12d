// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Controls.Localization;
using Nalix.Dashboard.Pages.Shared;
using PageTexts = Nalix.Dashboard.Pages.Resources.Language;

namespace Nalix.Dashboard.Pages.Tests;

/// <summary>
/// Tests for IntervalText.
/// </summary>
public sealed class IntervalTextTests
{
    [Theory]
    [InlineData(10_000, "10 s")]
    [InlineData(300_000, "5 min")]
    [InlineData(3_600_000, "1 h")]
    [InlineData(172_800_000, "2 d")]
    [InlineData(90_000, "90 s")]
    public void Interval_IsWrittenInOneUnit(long milliseconds, string expected)
        => Assert.Equal(expected, new ResxStringLocalizer<PageTexts>(new UiLanguage()).Interval(milliseconds));
}
