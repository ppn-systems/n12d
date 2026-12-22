// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.History;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Application.History;

/// <summary>
/// The state behind the history page: what is recorded, which metrics and range are picked, and their series.
/// </summary>
/// <remarks>
/// A burst of changes is debounced into one request, a newer request cancels the one in flight, and a late
/// answer is dropped.
/// </remarks>
/// <param name="reader">Reads the recorded history.</param>
public sealed class HistoryExplorer(IHistoryReader reader) : IDisposable
{
    /// <summary>The most metrics charted at once.</summary>
    public const int MaxSelected = 6;

    private const int MaxPoints = 600;
    private static readonly TimeSpan s_catalogSpan = TimeSpan.FromDays(30);
    private static readonly TimeSpan s_debounce = TimeSpan.FromMilliseconds(250);
    private static readonly string[] s_preselect = ["Process.CpuPercent", "Process.WorkingSetBytes", "Connections.TotalConnections"];

    private readonly List<string> _selected = [];
    private CancellationTokenSource? _load;
    private bool _preselected;
    private bool _disposed;

    /// <summary>Raised after any state change.</summary>
    public event Action? Changed;

    /// <summary>Gets what the server has recorded, once loaded.</summary>
    public HistoryCatalog? Catalog { get; private set; }

    /// <summary>Gets why the catalog could not be read.</summary>
    public Notice? CatalogError { get; private set; }

    /// <summary>Gets the picked metric paths, in chart order.</summary>
    public IReadOnlyList<string> Selected => _selected;

    /// <summary>Gets the picked range.</summary>
    public HistoryRange Range { get; private set; } = HistoryRange.Ending(TimeSpan.FromDays(1));

    /// <summary>Gets why the range cannot be used.</summary>
    public Notice? RangeError { get; private set; }

    /// <summary>Gets the last series read.</summary>
    public HistorySeries? Series { get; private set; }

    /// <summary>Gets why the series could not be read.</summary>
    public Notice? SeriesError { get; private set; }

    /// <summary>Gets a value indicating whether the catalog is being read.</summary>
    public bool IsLoadingCatalog { get; private set; }

    /// <summary>Gets a value indicating whether series are being read.</summary>
    public bool IsLoadingSeries { get; private set; }

    /// <summary>Finds a metric in the last series read.</summary>
    /// <param name="path">The metric path.</param>
    /// <returns>The metric, or <see langword="null"/> when nothing was recorded for it.</returns>
    public HistoryMetric? Find(string path) => Series?.Metrics.FirstOrDefault(m => string.Equals(m.Name, path, StringComparison.Ordinal));

    /// <summary>Lists the recordings, then reads the picked metrics.</summary>
    /// <returns>A task completing when the catalog is loaded.</returns>
    public async Task RefreshAsync()
    {
        if (IsLoadingCatalog || _disposed)
        {
            return;
        }

        IsLoadingCatalog = true;
        CatalogError = null;
        NOTIFY();
        try
        {
            long now = NOW();
            Catalog = await reader.GetHistoryCatalogAsync(now - (long)s_catalogSpan.TotalMilliseconds, now, CancellationToken.None);
            if (!_preselected)
            {
                _preselected = true;
                _selected.AddRange(s_preselect.Where(Catalog.Metrics.Contains));
            }

            SCHEDULE(TimeSpan.Zero);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            CatalogError = Notice.From(ex);
        }
        finally
        {
            IsLoadingCatalog = false;
            NOTIFY();
        }
    }

    /// <summary>Picks a metric, or removes it when already picked. Ignored when the selection is full.</summary>
    /// <param name="path">The metric path.</param>
    public void Toggle(string path)
    {
        if (!_selected.Remove(path))
        {
            if (_selected.Count >= MaxSelected)
            {
                return;
            }

            _selected.Add(path);
        }

        SCHEDULE(s_debounce);
        NOTIFY();
    }

    /// <summary>Changes the range.</summary>
    /// <param name="range">The new range.</param>
    public void SetRange(HistoryRange range)
    {
        ArgumentNullException.ThrowIfNull(range);
        Range = range;
        RangeError = null;
        if (Catalog is null)
        {
            _ = RefreshAsync();
        }
        else
        {
            SCHEDULE(range.Last is null ? s_debounce : TimeSpan.Zero);
        }

        NOTIFY();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _disposed = true;
        _load?.Cancel();
        _load?.Dispose();
        _load = null;
    }

    private static long NOW() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    private void SCHEDULE(TimeSpan delay)
    {
        if (_disposed)
        {
            return;
        }

        _load?.Cancel();
        _load?.Dispose();
        _load = new CancellationTokenSource();
        IsLoadingSeries = false;
        _ = LOAD(delay, _load.Token);
    }

    private async Task LOAD(TimeSpan delay, CancellationToken ct)
    {
        try
        {
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, ct);
            }

            SeriesError = null;
            RangeError = Range.Resolve(NOW(), Catalog is { Days.Count: > 0 } catalog ? catalog.Days[0].From : null, out long from, out long to);
            if (RangeError is not null || _selected.Count == 0)
            {
                Series = null;
                NOTIFY();
                return;
            }

            IsLoadingSeries = true;
            NOTIFY();

            // Buckets of a round length that start on the clock. The range grows to whole buckets, and there are no more of them
            // than one answer holds, or the server would pick an odd length of its own.
            string[] metrics = [.. _selected];
            int fit = HistoryPayload.FitPoints(metrics.Length, HistoryPayload.NameBytes(metrics), HistoryPayload.DefaultBudget);
            long step = HistoryStep.For(to - from, Math.Max(1, Catalog?.IntervalMs ?? 1), Math.Min(MaxPoints, fit));
            long start = Math.Max(0, HistoryStep.Start(from, step, (long)TimeZoneInfo.Local.GetUtcOffset(DateTimeOffset.FromUnixTimeMilliseconds(from)).TotalMilliseconds));
            int points = (int)Math.Max(2, ((to - start) / step) + 1);
            HistorySeries series = await reader.GetHistoryAsync(start, start + (points * step) - 1, points, metrics, ct);
            if (!ct.IsCancellationRequested)
            {
                Series = series;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (!ct.IsCancellationRequested)
            {
                Series = null;
                SeriesError = Notice.From(ex);
            }
        }

        // A cancelled load was replaced; the newer one owns the state now.
        if (!ct.IsCancellationRequested)
        {
            IsLoadingSeries = false;
            NOTIFY();
        }
    }

    private void NOTIFY()
    {
        if (!_disposed)
        {
            Changed?.Invoke();
        }
    }
}
