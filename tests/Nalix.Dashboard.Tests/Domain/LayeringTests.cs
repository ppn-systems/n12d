// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Reflection;
using Nalix.Dashboard.Application;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.Tests.TestSupport;

namespace Nalix.Dashboard.Tests.Domain;

/// <summary>
/// Tests for Layering.
/// </summary>
public sealed class LayeringTests
{
    [Test]
    public void Dependencies_PointInward()
    {
        Check.Equal(string.Empty, Own(typeof(Sections).Assembly));
        Check.Equal("Nalix.Dashboard.Domain", Own(typeof(DashboardStore).Assembly));
    }

    private static string Own(Assembly assembly) => string.Join(',', assembly.GetReferencedAssemblies()
        .Select(static a => a.Name!).Where(static n => n.StartsWith("Nalix.Dashboard", StringComparison.Ordinal)).Order());
}
