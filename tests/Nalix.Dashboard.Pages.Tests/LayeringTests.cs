// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Reflection;
using Nalix.Dashboard.Controls;
using Nalix.Dashboard.Pages.Shared;

namespace Nalix.Dashboard.Pages.Tests;

/// <summary>
/// Tests for the direction of dependencies in the user interface.
/// </summary>
public sealed class LayeringTests
{
    [Fact]
    public void Interface_NeverNamesAnAdapter()
    {
        Assert.Equal("Nalix.Dashboard.Domain", Own(typeof(UiFormat).Assembly));
        Assert.Equal("Nalix.Dashboard.Application,Nalix.Dashboard.Controls,Nalix.Dashboard.Domain", Own(typeof(StoreComponent).Assembly));
    }

    private static string Own(Assembly assembly) => string.Join(',', assembly.GetReferencedAssemblies()
        .Select(static a => a.Name!).Where(static n => n.StartsWith("Nalix.Dashboard", StringComparison.Ordinal)).Order());
}
