// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Reflection;
using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Application.Tests;

/// <summary>
/// Tests for Layering.
/// </summary>
public sealed class LayeringTests
{
    [Fact]
    public void Dependencies_PointInward()
    {
        Assert.Equal(string.Empty, Own(typeof(Sections).Assembly));
        Assert.Equal("Nalix.Dashboard.Domain", Own(typeof(DashboardStore).Assembly));
    }

    private static string Own(Assembly assembly) => string.Join(',', assembly.GetReferencedAssemblies()
        .Select(static a => a.Name!).Where(static n => n.StartsWith("Nalix.Dashboard", StringComparison.Ordinal)).Order());
}
