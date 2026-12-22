// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text.Json;
using System.Text.Json.Serialization;
using Nalix.Dashboard.Domain.Diagnostics;

namespace Nalix.Dashboard.Infrastructure.Browser;

/// <summary>
/// Stores the user's limits. Reading is forgiving: an entry from another version, or a damaged one, is skipped, so that it
/// takes neither the other limits nor the rest of the settings with it.
/// </summary>
internal sealed class MetricRulesJsonConverter : JsonConverter<IReadOnlyList<MetricRule>>
{
    /// <inheritdoc/>
    public override bool HandleNull => true;

    /// <inheritdoc/>
    public override IReadOnlyList<MetricRule> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        return document.RootElement.ValueKind == JsonValueKind.Array
            ? MetricRule.Clean(document.RootElement.EnumerateArray().Select(READ_RULE))
            : [];
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, IReadOnlyList<MetricRule> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (MetricRule rule in value)
        {
            writer.WriteStartObject();
            writer.WriteString("metric", rule.Metric);
            writer.WriteString("direction", rule.Direction.ToString());
            writer.WriteNumber("limit", rule.Limit);
            writer.WriteNumber("holdSeconds", rule.HoldSeconds);
            writer.WriteString("severity", rule.Severity.ToString());
            writer.WriteBoolean("enabled", rule.Enabled);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    // Metric, direction and limit are what makes a rule; the rest has a default.
    private static MetricRule? READ_RULE(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || TEXT(item, "metric") is not { } metric
            || !Enum.TryParse(TEXT(item, "direction"), out RuleDirection direction)
            || !item.TryGetProperty("limit", out JsonElement limit)
            || limit.ValueKind != JsonValueKind.Number
            || !limit.TryGetDouble(out double value))
        {
            return null;
        }

        MetricRule rule = new(metric, direction, value);
        if (item.TryGetProperty("holdSeconds", out JsonElement hold) && hold.ValueKind == JsonValueKind.Number && hold.TryGetInt32(out int seconds))
        {
            rule = rule with { HoldSeconds = seconds };
        }

        if (Enum.TryParse(TEXT(item, "severity"), out FindingSeverity severity))
        {
            rule = rule with { Severity = severity };
        }

        return rule with { Enabled = !item.TryGetProperty("enabled", out JsonElement enabled) || enabled.ValueKind != JsonValueKind.False };
    }

    private static string? TEXT(JsonElement item, string name)
        => item.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
