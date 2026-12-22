// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics;
using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Pages.Shared;

/// <summary>
/// Spreads the drawing of a large report over several browser tasks.
/// </summary>
/// <remarks>
/// Reading a large report and drawing it both take long on the browser's only thread, which all views share. A delay ends the
/// browser task that read it, so scrolling and typing get their turn first; <c>Task.Yield</c> would go on in the same task.
/// Every task that draws costs a layout, so views share one until it has taken long enough.
/// </remarks>
internal static class DrawingTurns
{
    // Giving the browser a turn has a price of its own, which only a report of this many bytes is worth.
    private const int LargeReport = 8 * 1024;

    // A view that takes longer than this ends the turn.
    private const double MaxTurnMs = 20;

    private static readonly Queue<Action> s_due = [];
    private static bool s_isDrawing;

    /// <summary>Tells whether a report is large enough to be drawn in a turn of its own.</summary>
    /// <param name="snapshot">The report.</param>
    /// <returns><see langword="true"/> when its views should wait.</returns>
    public static bool IsWorthATurn(ObservationSnapshot? snapshot) => snapshot is { PayloadBytes: > LargeReport };

    /// <summary>Lets a view draw soon, once however often it asks before that.</summary>
    /// <param name="draw">Draws the view; the same object every time.</param>
    public static void Add(Action draw)
    {
        if (!s_due.Contains(draw))
        {
            s_due.Enqueue(draw);
        }

        if (!s_isDrawing)
        {
            _ = DRAW_DUE();
        }
    }

    private static async Task DRAW_DUE()
    {
        s_isDrawing = true;
        try
        {
            while (s_due.Count > 0)
            {
                await Task.Delay(1);
                long started = Stopwatch.GetTimestamp();
                while (s_due.TryDequeue(out Action? draw))
                {
                    draw();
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
}
