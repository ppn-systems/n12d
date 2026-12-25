// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text.Json;
using Nalix.Dashboard.Controls.Localization;

namespace Nalix.Dashboard.Controls.Tests;

/// <summary>
/// Every field of the reports the server sends has a Vietnamese name.
/// </summary>
public sealed class FieldNamesTests
{
    // Written by the server only in place of another field or with a component the fake server lacks.
    private static readonly string[] s_notInTheReports = ["StoreType", "UnhealthyPools", "MiddlewareMetrics"];

    // Transports are names of their own; so are the groups of workers.
    private static readonly string[] s_transports = ["TCP", "DATAGRAM", "WEBSOCKET"];

    [Fact]
    public void EveryField_OfEveryReport_HasAVietnameseName()
    {
        IReadOnlyDictionary<string, string> names = ResxTexts.Read(typeof(FieldNames).Assembly, "Nalix.Dashboard.Controls.Resources.Fields.vi");
        using Stream file = typeof(FieldNamesTests).Assembly.GetManifestResourceStream("reports.json")!;
        using JsonDocument reports = JsonDocument.Parse(file);
        SortedSet<string> missing = new(StringComparer.Ordinal);
        foreach (JsonProperty section in reports.RootElement.EnumerateObject())
        {
            Check(section.Name, section.Value);
        }

        foreach (string field in s_notInTheReports.Where(field => !names.ContainsKey(field)))
        {
            _ = missing.Add(field);
        }

        Assert.Equal(string.Empty, string.Join(", ", missing));

        void Check(string path, JsonElement node)
        {
            foreach (JsonProperty property in node.ValueKind == JsonValueKind.Object ? node.EnumerateObject() : default)
            {
                bool isName = s_transports.Contains(property.Name) || path == "Tasks.WorkersByGroup";
                if (!isName && !names.ContainsKey(property.Name))
                {
                    _ = missing.Add(property.Name);
                }

                Check(path + "." + property.Name, property.Value);
            }

            foreach (JsonElement item in node.ValueKind == JsonValueKind.Array ? node.EnumerateArray() : default)
            {
                Check(path, item);
            }
        }
    }
}
