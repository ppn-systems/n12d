// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.IO.Compression;
using System.Text;
using Nalix.Dashboard.Application.History.Export;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.History.Export;
using Nalix.Dashboard.Domain.Metrics;

namespace Nalix.Dashboard.Infrastructure.Export;

/// <summary>
/// History as an Excel workbook with three sheets: the rows, the summary and what the file holds.
/// </summary>
/// <remarks>
/// A workbook is a zip of a few XML files, which the base library writes. It is worth it over CSV because Excel reads
/// CSV by the regional settings: where the comma is the decimal sign, as in Vietnam, 12.5 turns into a date and all columns end up in one.
/// </remarks>
internal sealed class ExcelHistoryDocument : IHistoryDocument
{
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Declaration = """<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""";
    private const string PackagePart = "application/vnd.openxmlformats-officedocument.spreadsheetml.";

    // Days between Excel's first day and the Unix epoch.
    private const long UnixEpochSerial = 25569;

    private readonly HistoryFileInfo _info;
    private readonly Utf8Writer _out = new();
    private readonly PendingStream _stream = new();
    private readonly ZipArchive _zip;
    private Stream? _sheet;

    /// <summary>Initializes an empty workbook.</summary>
    /// <param name="info">What the file describes.</param>
    public ExcelHistoryDocument(HistoryFileInfo info)
    {
        _info = info;
        _zip = new ZipArchive(_stream, ZipArchiveMode.Create, leaveOpen: true);
    }

    /// <inheritdoc/>
    public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <inheritdoc/>
    public string FileExtension => ".xlsx";

    /// <inheritdoc/>
    public ReadOnlyMemory<byte> Pending => _stream.Written;

    /// <inheritdoc/>
    public void ClearPending() => _stream.Clear();

    /// <inheritdoc/>
    public void Begin()
    {
        HistoryFileTexts texts = _info.Texts;
        PART("[Content_Types].xml", $"""
            {Declaration}<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="{PackagePart}sheet.main+xml"/><Override PartName="/xl/styles.xml" ContentType="{PackagePart}styles+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="{PackagePart}worksheet+xml"/><Override PartName="/xl/worksheets/sheet2.xml" ContentType="{PackagePart}worksheet+xml"/><Override PartName="/xl/worksheets/sheet3.xml" ContentType="{PackagePart}worksheet+xml"/></Types>
            """);
        PART("_rels/.rels", $"""
            {Declaration}<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="{Relations}/officeDocument" Target="xl/workbook.xml"/></Relationships>
            """);
        PART("xl/workbook.xml", $"""
            {Declaration}<workbook xmlns="{Main}" xmlns:r="{Relations}"><sheets><sheet name="{ESCAPE(texts.Data)}" sheetId="1" r:id="rId1"/><sheet name="{ESCAPE(texts.Summary)}" sheetId="2" r:id="rId2"/><sheet name="{ESCAPE(texts.Notes)}" sheetId="3" r:id="rId3"/></sheets></workbook>
            """);
        PART("xl/_rels/workbook.xml.rels", $"""
            {Declaration}<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="{Relations}/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="{Relations}/worksheet" Target="worksheets/sheet2.xml"/><Relationship Id="rId3" Type="{Relations}/worksheet" Target="worksheets/sheet3.xml"/><Relationship Id="rId4" Type="{Relations}/styles" Target="styles.xml"/></Relationships>
            """);

        // Cell styles: 0 plain, 1 a time, 2 a title.
        PART("xl/styles.xml", $"""
            {Declaration}<styleSheet xmlns="{Main}"><numFmts count="1"><numFmt numFmtId="164" formatCode="yyyy\-mm\-dd\ hh:mm:ss"/></numFmts><fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="3"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1" applyAlignment="1"><alignment vertical="top" wrapText="1"/></xf></cellXfs><cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles></styleSheet>
            """);

        OPEN_SHEET(1, "<cols><col min=\"1\" max=\"1\" width=\"20\" customWidth=\"1\"/><col min=\"2\" max=\"16384\" width=\"18\" customWidth=\"1\"/></cols>", freeze: true);
        _out.Write("<row>"u8);
        TITLE(texts.Time);
        for (int m = 0; m < _info.Names.Count; m++)
        {
            string unit = MetricUnit.Of(_info.Request.Metrics[m]);
            foreach (HistoryStat stat in _info.Request.Stats)
            {
                string? which = stat switch
                {
                    HistoryStat.Average => texts.ShortAverage,
                    HistoryStat.Minimum => texts.ShortMinimum,
                    HistoryStat.Maximum => texts.ShortMaximum,
                    HistoryStat.Value or _ => null,
                };
                TITLE(_info.Names[m] + (which is null ? null : ", " + which) + (unit.Length == 0 ? null : $" [{unit}]"));
            }
        }

        _out.Write("</row>"u8);
    }

    /// <inheritdoc/>
    public int AddRow(long time, ReadOnlySpan<double> values)
    {
        DateTimeOffset local = TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(time), _info.Zone);
        _out.Write("<row><c s=\"1\"><v>"u8);
        // Days with nine decimals, rounded up in whole numbers (1e9 / 86,400,000 = 625 / 54): a hair below the full minute,
        // some programs show the second before.
        long wall = time + (long)local.Offset.TotalMilliseconds;
        _out.Write(((UnixEpochSerial * 1_000_000_000) + (((wall * 625) + 53) / 54)) / 1e9);
        _out.Write("</v></c>"u8);
        foreach (double value in values)
        {
            NUMBER(value);
        }

        _out.Write("</row>"u8);
        if (_out.Written.Length > 32 * 1024)
        {
            DRAIN();
        }

        return 1;
    }

    /// <inheritdoc/>
    public void End(IReadOnlyList<MetricSummary> summary)
    {
        CLOSE_SHEET();
        HistoryFileTexts texts = _info.Texts;

        OPEN_SHEET(2, "<cols><col min=\"1\" max=\"2\" width=\"44\" customWidth=\"1\"/><col min=\"3\" max=\"7\" width=\"18\" customWidth=\"1\"/></cols>", freeze: true);
        _out.Write("<row>"u8);
        foreach (string title in new[] { texts.Metric, texts.Path, texts.Unit, texts.Minimum, texts.Average, texts.Percentile95, texts.Maximum })
        {
            TITLE(title);
        }

        _out.Write("</row>"u8);
        for (int m = 0; m < summary.Count; m++)
        {
            MetricSummary metric = summary[m];
            _out.Write("<row>"u8);
            TEXT(_info.Names[m]);
            TEXT(metric.Path);
            TEXT(MetricUnit.Of(metric.Path));
            NUMBER(metric.Minimum);
            NUMBER(metric.Average);
            NUMBER(metric.Percentile95);
            NUMBER(metric.Maximum);
            _out.Write("</row>"u8);
        }

        CLOSE_SHEET();

        OPEN_SHEET(3, "<cols><col min=\"1\" max=\"1\" width=\"120\" customWidth=\"1\"/></cols>", freeze: false);
        foreach (string line in texts.Explanation)
        {
            _out.Write("<row>"u8);
            TEXT(line);
            _out.Write("</row>"u8);
        }

        CLOSE_SHEET();
        _zip.Dispose();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _sheet?.Dispose();
        _zip.Dispose();
        _stream.Dispose();
    }

    private void PART(string name, string xml)
    {
        using Stream part = _zip.CreateEntry(name, CompressionLevel.Fastest).Open();
        part.Write(Encoding.UTF8.GetBytes(xml));
    }

    private void OPEN_SHEET(int number, string columns, bool freeze)
    {
        _sheet = _zip.CreateEntry($"xl/worksheets/sheet{number}.xml", CompressionLevel.Fastest).Open();
        _out.Write($"{Declaration}<worksheet xmlns=\"{Main}\">");
        _out.Write(freeze
            ? "<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>"u8
            : ""u8);
        _out.Write(columns);
        _out.Write("<sheetData>"u8);
    }

    private void CLOSE_SHEET()
    {
        _out.Write("</sheetData></worksheet>"u8);
        DRAIN();
        _sheet?.Dispose();
        _sheet = null;
    }

    private void DRAIN()
    {
        _sheet!.Write(_out.Written.Span);
        _out.Clear();
    }

    private void NUMBER(double value)
    {
        if (!double.IsFinite(value))
        {
            _out.Write("<c/>"u8);
            return;
        }

        _out.Write("<c><v>"u8);
        _out.Write(value);
        _out.Write("</v></c>"u8);
    }

    private void TITLE(string text) => CELL("<c s=\"2\" t=\"inlineStr\"><is><t>"u8, text);

    private void TEXT(string text) => CELL("<c t=\"inlineStr\"><is><t>"u8, text);

    private void CELL(ReadOnlySpan<byte> opening, string text)
    {
        _out.Write(opening);
        _out.Write(ESCAPE(text));
        _out.Write("</t></is></c>"u8);
    }

    // XML has no way to write control characters, not even escaped.
    private static string ESCAPE(string text) => System.Security.SecurityElement.Escape(string.Concat(text.Where(static c => !char.IsControl(c)))) ?? string.Empty;

    // The archive writes here; the bytes leave as soon as they are taken. It cannot seek, so the archive never goes back.
    private sealed class PendingStream : Stream
    {
        private readonly MemoryStream _bytes = new();

        public ReadOnlyMemory<byte> Written => _bytes.GetBuffer().AsMemory(0, (int)_bytes.Length);

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public void Clear() => _bytes.SetLength(0);

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => _bytes.Write(buffer, offset, count);

        public override void Write(ReadOnlySpan<byte> buffer) => _bytes.Write(buffer);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _bytes.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
