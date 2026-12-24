// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text.Json;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.FakeServer;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Controls.Tests;

/// <summary>
/// Tests for UiUnit and UiChartLimit.
/// </summary>
public sealed class UiUnitTests
{
    private const double Gibi = 1024d * 1024 * 1024;

    [Theory]
    [InlineData("CpuPercent", "80", 80)]
    [InlineData("CpuPercent", " 80 % ", 80)]
    [InlineData("CpuPercent", "-2.5", -2.5)]
    [InlineData("WorkingSetBytes", "1.5 GiB", 1.5 * Gibi)]
    [InlineData("WorkingSetBytes", "1,5gb", 1.5 * Gibi)]
    [InlineData("WorkingSetBytes", "1.5G", 1.5 * Gibi)]
    [InlineData("WorkingSetBytes", "512", 512)]
    [InlineData("WorkingSetMB", "2 GiB", 2048)]
    [InlineData("AllocationBytesPerSecond", "1 KB/s", 1024)]
    [InlineData("BytesRentedPerSecond", "1.5 MiB/s", 1_572_864)]
    [InlineData("RoundTripMs", "500", 500)]
    [InlineData("RoundTripMs", "1.5 s", 1500)]
    [InlineData("UptimeSeconds", "2m", 120)]
    [InlineData("GcPerSecond", "3/s", 3)]
    [InlineData("TotalPackets", "1,250", 1250)]
    [InlineData("TotalPackets", "1.250.000", 1250000)]
    [InlineData("TotalPackets", "1,250.5", 1250.5)]
    [InlineData("TotalPackets", "1.250,5", 1250.5)]
    [InlineData("TotalPackets", "0,125", 0.125)]
    public void TryRead_UnderstandsWhatPeopleType(string name, string text, double expected)
    {
        int unit = 0;
        Assert.True(UiUnit.TryRead(UiUnit.For(name), text, ref unit, out double value), text);
        Assert.Equal(expected, value, 6);
    }

    [Theory]
    [InlineData("CpuPercent", "")]
    [InlineData("CpuPercent", null)]
    [InlineData("CpuPercent", "%")]
    [InlineData("CpuPercent", "80 GiB")]
    [InlineData("WorkingSetBytes", "GiB")]
    [InlineData("WorkingSetBytes", "1-2")]
    [InlineData("RoundTripMs", "NaN")]
    public void TryRead_RefusesTheRest(string name, string? text)
    {
        int unit = 0;
        Assert.False(UiUnit.TryRead(UiUnit.For(name), text, ref unit, out double value), text);
        Assert.True(double.IsNaN(value), "NaN");
        Assert.Equal(0, unit);
    }

    [Fact]
    public void TryRead_ABareNumberTakesTheChosenUnit()
    {
        IReadOnlyList<UiUnit> units = UiUnit.For("WorkingSetBytes");
        int unit = 3;
        Assert.True(UiUnit.TryRead(units, "1.5", ref unit, out double value), "read");
        Assert.Equal(1.5 * Gibi, value);
        Assert.True(UiUnit.TryRead(units, "1.5 mib", ref unit, out _), "read");
        Assert.Equal("MiB", units[unit].Symbol);
    }

    [Theory]
    [InlineData("CpuPercent", 80, "80%")]
    [InlineData("WorkingSetBytes", 1.5 * Gibi, "1.5 GiB")]
    [InlineData("WorkingSetBytes", 1000, "1,000 B")]
    [InlineData("WorkingSetBytes", 0, "0 B")]
    [InlineData("WorkingSetMB", 1024, "1 GiB")]
    [InlineData("RoundTripMs", 500, "500 ms")]
    [InlineData("RoundTripMs", 90000, "1.5 min")]
    [InlineData("TotalPackets", 1250, "1,250")]
    [InlineData("TotalPackets", double.NaN, "—")]
    public void Write_IsShortAndExact(string name, double value, string expected) => Assert.Equal(expected, UiUnit.Write(name, value));

    [Theory]
    [InlineData("TotalBytesSent", 1536)]
    [InlineData("SmoothedRttUs", 2000)]
    [InlineData("CleanupIntervalSecs", 5)]
    [InlineData("HitRatePermille", 855)]
    [InlineData("HighCpuThreshold", 80)]
    [InlineData("Throughput", 18)]
    public void For_KnowsTheUnitTheValueIsShownIn(string name, double value)
    {
        string shown = UiFormat.Auto(name, value);
        string symbol = UiUnit.For(name)[UiUnit.Best(UiUnit.For(name), value)].Symbol;
        Assert.NotEmpty(symbol);
        Assert.EndsWith(symbol, shown, StringComparison.Ordinal);
    }

    [Fact]
    public void Bytes_AreTheSameOnScreenAndInFiles()
    {
        List<string> names = ["BytesRentedPerSecond", .. FieldsOfTheReports(), .. MetricsOfTheHistory()];
        Assert.All(names, static name => Assert.True(
            UiFormat.IsBytes(name) == MetricUnit.Of(name) is "bytes" or "bytes/s" or "MiB" or "MiB/s", name + ": " + MetricUnit.Of(name)));
        Assert.Equal("1.2 MiB/s", UiFormat.Auto("BytesRentedPerSecond", 1_258_291));
    }

    private static List<string> FieldsOfTheReports()
    {
        using Stream file = typeof(UiUnitTests).Assembly.GetManifestResourceStream("reports.json")!;
        using JsonDocument reports = JsonDocument.Parse(file);
        List<string> fields = [];
        Add(reports.RootElement);
        Assert.NotEmpty(fields);
        return fields;

        void Add(JsonElement node)
        {
            foreach (JsonProperty property in node.ValueKind == JsonValueKind.Object ? node.EnumerateObject() : default)
            {
                if (property.Value.ValueKind == JsonValueKind.Number)
                {
                    fields.Add(property.Name);
                }

                Add(property.Value);
            }

            foreach (JsonElement item in node.ValueKind == JsonValueKind.Array ? node.EnumerateArray() : default)
            {
                Add(item);
            }
        }
    }

    private static List<string> MetricsOfTheHistory()
    {
        byte[] query = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, long>
        {
            [RuntimeObservationHistory.From] = 0,
            [RuntimeObservationHistory.To] = long.MaxValue,
        });
        using JsonDocument catalog = JsonDocument.Parse(new FakeHistory(new FakeReports()).Answer(query, 1_700_000_000_000)!);
        return [.. catalog.RootElement.GetProperty(RuntimeObservationHistory.Metrics).EnumerateArray().Select(static m => MetricPaths.FieldOf(m.GetString()!))];
    }

    [Fact]
    public void ChartLimit_MakesRoomOnlyWithinReach()
    {
        Assert.Equal((5, 80), new UiChartLimit(80, UiTone.Warn).Extend(5, 20));
        Assert.Equal((5, 20), new UiChartLimit(5000, UiTone.Warn).Extend(5, 20));
        Assert.Equal((5, 20), new UiChartLimit(10, UiTone.Warn).Extend(5, 20));
        Assert.Equal((-8, 20), new UiChartLimit(-8, UiTone.Warn).Extend(-5, 20));
        Assert.Equal((5, 20), new UiChartLimit(-8, UiTone.Warn).Extend(5, 20));
    }
}
