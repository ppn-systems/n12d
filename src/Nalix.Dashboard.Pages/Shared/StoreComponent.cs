// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics;
using Microsoft.AspNetCore.Components;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.Controls;
using Nalix.Dashboard.Application;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Pages.Shared;

/// <summary>
/// Base for views bound to <see cref="DashboardStore"/>: re-renders on store changes and keeps the
/// sections returned by <see cref="WatchedTargets"/> in the sampled set while the view is open.
/// </summary>
public abstract class StoreComponent : ComponentBase, IDisposable
{
    // Giving the browser a turn has a price of its own, which only a report of this many bytes is worth.
    private const int LargeReport = 8 * 1024;

    // A view that takes longer than this has a browser task to itself.
    private const double MaxTurnMs = 20;

    // The browser has one thread, and so all views share one queue.
    private static readonly Queue<StoreComponent> s_due = [];
    private static bool s_isDrawing;

    private IDisposable? _watch;
    private RuntimeObservationTargets _watched;
    private bool _isDue;
    private bool _disposed;

    /// <summary>Gets the dashboard store.</summary>
    [Inject]
    protected DashboardStore Store { get; set; } = default!;

    /// <summary>Gets the sections this view needs sampled; override to request more than the basics.</summary>
    protected virtual RuntimeObservationTargets WatchedTargets => RuntimeObservationTargets.NONE;

    /// <summary>Gets the changes this view shows; override to skip re-rendering for the others.</summary>
    protected virtual StoreChange RenderOn => StoreChange.All;

    /// <summary>Releases the store subscription.</summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc/>
    protected override void OnInitialized() => Store.Changed += ON_CHANGED;

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        RuntimeObservationTargets targets = WatchedTargets;
        if (targets != _watched)
        {
            _watch?.Dispose();
            _watch = targets == RuntimeObservationTargets.NONE ? null : Store.Watch(targets);
            _watched = targets;
        }
    }

    /// <summary>Releases the store subscription.</summary>
    /// <param name="disposing">Whether called from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (disposing)
        {
            Store.Changed -= ON_CHANGED;
            _watch?.Dispose();
        }
    }

    /// <summary>Called right before the view draws a change of the store, and not when its parent draws it again.</summary>
    protected virtual void OnStoreChanged()
    {
    }

    /// <summary>Gets a metric series by path.</summary>
    /// <param name="path">The metric path.</param>
    /// <returns>The series, or <see langword="null"/>.</returns>
    protected MetricSeries? Series(string path) => Store.History.Get(path);

    /// <summary>Gets the latest value of a metric, or NaN.</summary>
    /// <param name="path">The metric path.</param>
    /// <returns>The value.</returns>
    protected double Latest(string path) => Store.History.Get(path)?.Latest ?? double.NaN;

    /// <summary>Formats the latest value of a metric with <see cref="UiFormat.Auto"/> rules.</summary>
    /// <param name="path">The metric path.</param>
    /// <returns>The display text.</returns>
    protected string Show(string path)
    {
        int dot = path.LastIndexOf('.');
        return UiFormat.Auto(dot < 0 ? path : path[(dot + 1)..], Latest(path));
    }

    /// <summary>Builds the URL of the metric explorer for a path.</summary>
    /// <param name="path">The metric path.</param>
    /// <returns>The relative URL.</returns>
    protected static string MetricUrl(string path) => "metric?p=" + Uri.EscapeDataString(path);

    /// <summary>Gets the section that owns a metric path, from its first segment.</summary>
    /// <param name="path">The metric path.</param>
    /// <returns>The section, or <see langword="null"/> for derived or unknown paths.</returns>
    protected static SectionInfo? SectionOf(string? path) => Sections.FindByMetric(path);

    private void ON_CHANGED(StoreChange change)
    {
        change &= RenderOn;
        if (change == StoreChange.Samples && Store.Latest is { PayloadBytes: > LargeReport })
        {
            if (!_isDue)
            {
                _isDue = true;
                s_due.Enqueue(this);
            }

            if (!s_isDrawing)
            {
                _ = DRAW_DUE();
            }
        }
        else if (change != StoreChange.None)
        {
            DRAW();
        }
    }

    // Reading a large report and drawing it both take long on the browser's only thread. The delay ends the browser task that
    // read it, so scrolling and typing get their turn first; Task.Yield would go on in the same task. Every task that
    // draws costs a layout, so views share one until it has taken long enough.
    private static async Task DRAW_DUE()
    {
        s_isDrawing = true;
        try
        {
            while (s_due.Count > 0)
            {
                await Task.Delay(1);
                long started = Stopwatch.GetTimestamp();
                while (s_due.TryDequeue(out StoreComponent? view))
                {
                    view._isDue = false;
                    if (!view._disposed)
                    {
                        view.DRAW();
                    }

                    if (Stopwatch.GetElapsedTime(started).TotalMilliseconds > MaxTurnMs)
                    {
                        break;
                    }
                }
            }
        }
        finally
        {
            s_isDrawing = false;
        }
    }

    private void DRAW()
    {
        OnStoreChanged();
        _ = InvokeAsync(StateHasChanged);
    }
}
