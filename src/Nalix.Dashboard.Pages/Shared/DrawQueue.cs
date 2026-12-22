// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics;

namespace Nalix.Dashboard.Pages.Shared;

/// <summary>
/// Draws views in browser tasks of their own, so that scrolling and typing get a turn in between.
/// </summary>
/// <remarks>
/// Reading a large report and drawing it both take long on the browser's only thread, which is also why all views share this
/// one queue. Every task that draws costs a layout, so views share one until it has taken long enough.
/// </remarks>
internal static class DrawQueue
{
    // A view that takes longer than this has a browser task to itself.
    private const double MaxTurnMs = 20;

    private static readonly Queue<Action> s_due = [];
    private static bool s_isDrawing;

    /// <summary>Draws a view as soon as the browser has had a turn.</summary>
    /// <param name="draw">Draws the view.</param>
    public static void Add(Action draw)
    {
        s_due.Enqueue(draw);
        if (!s_isDrawing)
        {
            _ = DRAW_ALL();
        }
    }

    private static async Task DRAW_ALL()
    {
        s_isDrawing = true;
        try
        {
            while (s_due.Count > 0)
            {
                // The delay ends the browser task that read the report; Task.Yield would go on in the same task.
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
