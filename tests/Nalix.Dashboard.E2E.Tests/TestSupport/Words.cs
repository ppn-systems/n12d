// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.E2E.Tests.TestSupport;

/// <summary>
/// The words the tests look for, written out rather than read from the resources: they are what a user sees.
/// </summary>
internal sealed record Words
{
    public static readonly Words English = new()
    {
        Code = "en",
        Name = "English",
        Connect = "Connect",
        Areas = "Areas",
        More = "More",
        Settings = "Settings",
        Live = "Live",
        Pause = "Pause sampling",
        Paused = "Paused",
        NotRegistered = "The server does not register this component",
        SamplesKept = "([0-9]+) samples kept",
    };

    public static readonly Words Vietnamese = new()
    {
        Code = "vi",
        Name = "Tiếng Việt",
        Connect = "Kết nối",
        Areas = "Khu vực",
        More = "Thêm",
        Settings = "Cài đặt",
        Live = "Trực tiếp",
        Pause = "Tạm dừng lấy mẫu",
        Paused = "Tạm dừng",
        NotRegistered = "Server chưa bật thành phần này",
        SamplesKept = "giữ ([0-9]+) mẫu",
    };

    /// <summary>Gets the language code.</summary>
    public required string Code { get; init; }

    /// <summary>Gets the language's own name.</summary>
    public required string Name { get; init; }

    public required string Connect { get; init; }

    public required string Areas { get; init; }

    public required string More { get; init; }

    public required string Settings { get; init; }

    public required string Live { get; init; }

    public required string Pause { get; init; }

    public required string Paused { get; init; }

    public required string NotRegistered { get; init; }

    /// <summary>Gets the pattern of the number of samples on the metric page.</summary>
    public required string SamplesKept { get; init; }

    /// <summary>Finds the words of a language.</summary>
    /// <param name="code">The language code.</param>
    /// <returns>The words.</returns>
    public static Words Of(string code) => code == Vietnamese.Code ? Vietnamese : English;
}
