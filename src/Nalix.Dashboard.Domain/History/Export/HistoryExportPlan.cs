// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Domain.History.Export;

/// <summary>
/// Which stretches of time an export reads, and an estimate of what comes out.
/// </summary>
/// <param name="Segments">What to read, oldest first and without overlap. Days without a recording are left out.</param>
/// <param name="Samples">The most samples per metric in it.</param>
/// <param name="Rows">The estimated rows of data in the file.</param>
/// <param name="Requests">The estimated requests to the server.</param>
/// <param name="Bytes">The estimated file size.</param>
public sealed record HistoryExportPlan(IReadOnlyList<HistorySegment> Segments, long Samples, long Rows, int Requests, long Bytes)
{
    // Measured on recorded days of a server: digits with their separators.
    private const double TimeBytes = 30;
    private const double CsvValueBytes = 7.5;
    private const double ExcelValueBytes = 5;
    private const double ExcelTimeBytes = 7;
    private const double ExcelFrameBytes = 4000;

    // Reading, sending and unpacking one piece, measured in Chromium, and the pause of half a round trip after it.
    private const double WorkPerRequestMs = 35;
    private const double RoundTripsPerRequest = 1.5;

    /// <summary>Gets a value indicating whether a spreadsheet cannot show every row.</summary>
    public bool ExceedsSpreadsheet => Rows + 1 > HistoryExportRequest.SpreadsheetRows;

    /// <summary>Tells why the plan cannot become a file of a format.</summary>
    /// <param name="format">The format.</param>
    /// <returns><see langword="null"/> when it can.</returns>
    public Notice? Check(HistoryFileFormat format)
        => Rows == 0 ? new Notice(NoticeCode.ExportEmpty)
            : format == HistoryFileFormat.Excel && ExceedsSpreadsheet ? new Notice(NoticeCode.ExportTooLong, new Quantity("Rows", HistoryExportRequest.SpreadsheetRows))
            : null;

    /// <summary>Estimates how long the export takes.</summary>
    /// <param name="roundTripMs">How long the server takes to answer.</param>
    /// <returns>The time; a slow line or phone takes longer.</returns>
    public TimeSpan Duration(double roundTripMs) => TimeSpan.FromMilliseconds(Requests * (WorkPerRequestMs + (RoundTripsPerRequest * roundTripMs)));

    /// <summary>Plans an export.</summary>
    /// <param name="catalog">What is recorded.</param>
    /// <param name="request">What to export.</param>
    /// <param name="offsetMs">The local offset from UTC, so that buckets start on the local clock.</param>
    /// <returns>The plan.</returns>
    public static HistoryExportPlan Create(HistoryCatalog catalog, HistoryExportRequest request, long offsetMs)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(request);

        List<HistorySegment> segments = [];
        long samples = 0;
        double recorded = 0;
        foreach (HistoryDay day in catalog.Days)
        {
            long first = Math.Max(day.From, request.From);
            long last = Math.Min(day.To, request.To);
            if (day.Samples == 0 || last < first)
            {
                continue;
            }

            samples += day.Samples;
            recorded += Math.Max(1, day.Samples * ((double)(last - first) / Math.Max(1, day.To - day.From)));
            if (request.EverySample)
            {
                ADD_SAMPLES(segments, day, first, last, INTERVAL(day, catalog.IntervalMs));
            }
            else
            {
                long step = request.Minimum ? DIVISOR(request.StepMs, INTERVAL(day, catalog.IntervalMs)) : request.StepMs;
                ADD_BUCKETS(segments, HistoryStep.Start(first, request.StepMs, offsetMs), last, step, request.StepMs);
            }
        }

        long rows = (long)recorded;
        if (!request.EverySample)
        {
            // Empty buckets are rows too: a regular grid is what an average is for.
            rows = segments.Count == 0 ? 0 : ((segments[^1].Last - segments[0].From) / request.StepMs) + 1;
        }

        HistoryPieces pieces = HistoryPieces.For(request.Metrics, HistoryPayload.DefaultBudget);
        long requests = segments.Sum(s => (s.Buckets + pieces.Points - 1) / pieces.Points) * pieces.Groups.Count;
        double bytes = SIZE(request, rows);
        return new HistoryExportPlan(
            segments, samples, request.Format == HistoryFileFormat.CsvLong ? rows * request.Metrics.Count : rows, (int)Math.Min(int.MaxValue, requests), (long)bytes);
    }

    // One bucket per sample. The recorder ticks at a fixed rate, so buckets centred on the day's first sample keep every
    // other sample in the middle too, far from the edges where two could share a bucket and leave the next one empty.
    private static void ADD_SAMPLES(List<HistorySegment> segments, HistoryDay day, long first, long last, long step)
    {
        long start = day.From - (step / 2);
        start += (first - start) / step * step;
        if (segments.Count > 0)
        {
            start = Math.Max(start, segments[^1].Last + 1);
        }

        segments.Add(new HistorySegment(start, last, step));
    }

    // Buckets on the clock. A bucket that two day files share is read once.
    private static void ADD_BUCKETS(List<HistorySegment> segments, long start, long last, long step, long width)
    {
        if (segments.Count > 0)
        {
            HistorySegment previous = segments[^1];
            long covered = previous.From + ((((previous.Last - previous.From) / width) + 1) * width);
            if (start <= covered)
            {
                if (previous.StepMs == step)
                {
                    segments[^1] = previous with { Last = last };
                    return;
                }

                segments[^1] = previous with { Last = covered - 1 };
                start = covered;
                if (last < start)
                {
                    return;
                }
            }
        }

        segments.Add(new HistorySegment(start, last, step));
    }

    // The catalog knows only the interval in use now; a day recorded more often shows it by its number of samples.
    private static long INTERVAL(HistoryDay day, long current)
    {
        long interval = Math.Max(1, current);
        if (day.Samples < 10)
        {
            return interval;
        }

        double spacing = (double)(day.To - day.From) / (day.Samples - 1);
        return spacing < interval * 0.75 ? Math.Max(1000, (long)Math.Round(spacing / 1000) * 1000) : interval;
    }

    // The widest part of a bucket that is no longer than the interval and fits a whole number of times.
    private static long DIVISOR(long width, long interval)
    {
        long parts = Math.Max(1, (width + interval - 1) / interval);
        while (width % parts != 0)
        {
            parts++;
        }

        return width / parts;
    }

    private static double SIZE(HistoryExportRequest request, long rows)
    {
        double numbers = (double)rows * request.Metrics.Count * request.Stats.Count;
        return request.Format switch
        {
            HistoryFileFormat.Excel => ExcelFrameBytes + (rows * ExcelTimeBytes) + (numbers * ExcelValueBytes),
            HistoryFileFormat.CsvLong => (rows * request.Metrics.Sum(static m => TimeBytes + m.Length + MetricUnit.Of(m).Length + 2)) + (numbers * CsvValueBytes),
            HistoryFileFormat.Json => (rows * (TimeBytes + 4)) + (numbers * CsvValueBytes),
            HistoryFileFormat.CsvWide or _ => (rows * TimeBytes) + (numbers * CsvValueBytes),
        };
    }
}
