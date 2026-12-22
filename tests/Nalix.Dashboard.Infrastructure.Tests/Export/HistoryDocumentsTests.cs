// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Nalix.Dashboard.Application.History.Export;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.History.Export;
using Nalix.Dashboard.Infrastructure.Export;

namespace Nalix.Dashboard.Infrastructure.Tests.Export;

/// <summary>
/// Tests for HistoryDocuments.
/// </summary>
public sealed class HistoryDocumentsTests
{
    private static readonly TimeZoneInfo s_zone = TimeZoneInfo.CreateCustomTimeZone("+7", TimeSpan.FromHours(7), "+7", "+7");
    private static readonly long s_time = new DateTimeOffset(2026, 12, 16, 7, 0, 5, 250, TimeSpan.FromHours(7)).ToUnixTimeMilliseconds();

    [Fact]
    public void CsvWide_HasBomOffsetUnitsAndEmptyCells()
    {
        string csv = Text(Write(HistoryFileFormat.CsvWide, 0, ["Process.CpuPercent", "Count"], [12.5, double.NaN], [-3, 123456789]));
        Assert.Equal("\uFEFFtime,Process.CpuPercent [%],Count\n2026-12-16T07:00:05.250+07:00,12.5,\n2026-12-16T07:00:15.250+07:00,-3,123456789\n", csv);
    }

    [Fact]
    public void CsvWide_Averages_HaveAColumnEach()
    {
        string csv = Text(Write(HistoryFileFormat.CsvWide, 60_000, ["X.Bytes"], [1, 2]));
        Assert.Equal("\uFEFFtime,X.Bytes avg [bytes],X.Bytes max [bytes]\n2026-12-16T07:00:05+07:00,1,2\n", csv);
    }

    [Fact]
    public void CsvLong_LeavesGapsOut()
    {
        string csv = Text(Write(HistoryFileFormat.CsvLong, 0, ["A.Ms", "B"], [1, double.NaN], [2, 3]));
        Assert.Equal(
            "\uFEFFtime,metric,value,unit\n2026-12-16T07:00:05.250+07:00,A.Ms,1,ms\n2026-12-16T07:00:15.250+07:00,A.Ms,2,ms\n2026-12-16T07:00:15.250+07:00,B,3,\n", csv);
    }

    [Theory]
    [InlineData("=cmd|' /C calc'!A0")]
    [InlineData("+1")]
    [InlineData("-1")]
    [InlineData("@SUM(A1)")]
    public void Csv_TextThatLooksLikeAFormula_IsDisarmed(string metric)
    {
        foreach (HistoryFileFormat format in new[] { HistoryFileFormat.CsvWide, HistoryFileFormat.CsvLong })
        {
            Assert.Contains(",'" + metric, Text(Write(format, 0, [metric], [-5])), StringComparison.Ordinal);
        }

        HistoryFileInfo info = Info(HistoryFileFormat.CsvWide, 0, [metric]);
        Assert.Contains("'" + metric + ",'" + metric, Text(new HistoryDocuments().Summarize(info, [new(metric, 1, -5, -5, -5, -5)])), StringComparison.Ordinal);
    }

    [Fact]
    public void Json_IsCompleteAndNamesColumnsInOrder()
    {
        using JsonDocument json = JsonDocument.Parse(Write(HistoryFileFormat.Json, 0, ["Process.CpuPercent", "B\"é"], [12.5, double.NaN], [1, 2]));
        JsonElement root = json.RootElement;
        Assert.Equal(["time", "Process.CpuPercent", "B\"é"], root.GetProperty("columns").EnumerateArray().Select(static c => c.GetString()));
        Assert.Equal("""["2026-12-16T07:00:05.250+07:00",12.5,null]""", root.GetProperty("rows")[0].GetRawText());
        Assert.Equal("%", root.GetProperty("metrics")[0].GetProperty("unit").GetString());
        Assert.Equal("samples", root.GetProperty("summaryOf").GetString());
        Assert.True(root.GetProperty("summary")[0].TryGetProperty("min", out _), "a real minimum");
    }

    [Fact]
    public void Json_OfAverages_DoesNotCallThemMinimum()
    {
        using JsonDocument json = JsonDocument.Parse(Write(HistoryFileFormat.Json, 60_000, ["A"], [1, 2]));
        JsonElement summary = json.RootElement.GetProperty("summary")[0];
        Assert.False(summary.TryGetProperty("min", out _));
        Assert.True(summary.TryGetProperty("lowestAverage", out _));
    }

    [Fact]
    public void Excel_IsAWorkbookWithDatesNumbersAndThreeSheets()
    {
        using ZipArchive zip = new(new MemoryStream(Write(HistoryFileFormat.Excel, 0, ["=A<&>", "B"], [12.5, double.NaN], [1, 2])));
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            using Stream part = entry.Open();
            _ = XDocument.Load(part);
        }

        using Stream data = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        XElement[] rows = [.. XDocument.Load(data).Descendants(ns + "row")];
        Assert.Equal(["Time", "n:=A<&>", "n:B"], rows[0].Elements(ns + "c").Select(static c => c.Value));

        // 2026-12-16 07:00:05.250 on the wall clock.
        double serial = double.Parse(rows[1].Elements(ns + "c").First().Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(new DateTime(2026, 12, 16, 7, 0, 5, 250), DateTime.FromOADate(serial), TimeSpan.FromMilliseconds(1));
        Assert.Equal(["12.5", ""], rows[1].Elements(ns + "c").Skip(1).Select(static c => c.Value));
        Assert.NotNull(zip.GetEntry("xl/worksheets/sheet3.xml"));
    }

    [Fact]
    public void Excel_TimeIsNeverBelowTheExactOne()
    {
        using ZipArchive zip = new(new MemoryStream(Write(HistoryFileFormat.Excel, 0, ["A"], [.. Enumerable.Range(0, 100).Select(static _ => new[] { 1d })])));
        using Stream data = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        decimal[] serials = [.. XDocument.Load(data).Descendants(ns + "row").Skip(1)
            .Select(row => decimal.Parse(row.Elements(ns + "c").First().Value, System.Globalization.CultureInfo.InvariantCulture))];

        for (int r = 0; r < 100; r++)
        {
            // Otherwise 00:05:00 is shown as 00:04:59.
            decimal exact = 25569m + ((s_time + (r * 10_000) + (7 * 3_600_000)) / 86_400_000m);
            Assert.InRange(serials[r] - exact, 0m, 0.000000002m);
        }
    }

    [Fact]
    public void NoFormat_HoldsMoreThanWasAskedFor()
    {
        // The info has no place for a key; this keeps the server's address and other settings from slipping in unnoticed.
        Assert.Equal(["IntervalMs", "Names", "Request", "Server", "Texts", "Zone"], typeof(HistoryFileInfo).GetProperties().Select(static p => p.Name).Order());
    }

    private static byte[] Write(HistoryFileFormat format, long step, string[] metrics, params double[][] rows)
    {
        using MemoryStream file = new();
        using IHistoryDocument document = new HistoryDocuments().Create(Info(format, step, metrics));
        void Drain()
        {
            file.Write(document.Pending.Span);
            document.ClearPending();
        }

        document.Begin();
        for (int r = 0; r < rows.Length; r++)
        {
            Drain();
            document.AddRow(s_time + (r * 10_000), rows[r]);
        }

        document.End([.. metrics.Select(static m => new MetricSummary(m, 2, 1, 2, 3, 4))]);
        Drain();
        return file.ToArray();
    }

    private static HistoryFileInfo Info(HistoryFileFormat format, long step, string[] metrics) => new(
        new HistoryExportRequest(metrics, s_time, s_time + 20_000, step, false, format), "prod", 10_000, s_zone, [.. metrics.Select(m => format == HistoryFileFormat.Excel ? "n:" + m : m)],
        new("Data", "Summary", "Notes", "Time", "Metric", "Path", "Unit", "Min", "Avg", "P95", "Max", "avg", "min", "max", ["One", "Two"]));

    private static string Text(byte[] bytes) => Encoding.UTF8.GetString(bytes);
}
