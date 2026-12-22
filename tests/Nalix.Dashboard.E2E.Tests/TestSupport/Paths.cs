// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.E2E.Tests.TestSupport;

/// <summary>
/// Where the tests find and leave their files.
/// </summary>
internal static class Paths
{
    private static readonly string s_repository = FIND_REPOSITORY();

    /// <summary>Gets the published site.</summary>
    public static string Site { get; } =
        System.Environment.GetEnvironmentVariable("N12D_E2E_SITE") is { Length: > 0 } site
            ? Path.GetFullPath(site)
            : Path.Combine(s_repository, "artifacts", "publish", "Nalix.Dashboard", "release", "wwwroot");

    /// <summary>Gets the fake server, built in the same configuration as the tests.</summary>
    public static string FakeServer { get; } = Path.Combine(
        s_repository, "artifacts", "bin", "Nalix.Dashboard.FakeServer", new DirectoryInfo(AppContext.BaseDirectory).Name, "Nalix.Dashboard.FakeServer.dll");

    /// <summary>Gets the folder for the screenshots and traces of failed tests.</summary>
    public static string Failures { get; } = Path.Combine(s_repository, "artifacts", "e2e");

    private static string FIND_REPOSITORY()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "src", "Nalix.Dashboard.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException($"{AppContext.BaseDirectory} is not inside the repository.");
    }
}
