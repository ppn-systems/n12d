// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Controls.Tables;

/// <summary>
/// Puts the rows of a table in order. An order is a list of row indexes, first on screen first.
/// </summary>
internal static class UiTableOrder
{
    /// <summary>Sorts rows by a column; equal ones keep the order they were sent in, and missing values come last.</summary>
    /// <param name="order">The rows to sort.</param>
    /// <param name="rows">All rows.</param>
    /// <param name="columns">The columns.</param>
    /// <param name="column">The index of the column.</param>
    /// <param name="descending">Whether the largest value comes first.</param>
    public static void Sort(Span<int> order, IReadOnlyList<ReportNode> rows, UiTableColumns columns, int column, bool descending)
    {
        ReportNode?[] cells = new ReportNode?[rows.Count];
        foreach (int row in order)
        {
            cells[row] = columns.Cell(rows[row], column);
        }

        order.Sort((a, b) =>
        {
            int result = COMPARE(cells[a], cells[b], descending);
            return result != 0 ? result : a.CompareTo(b);
        });
    }

    /// <summary>
    /// Tells whether rows changed places. Rows that come and go leave the others in their order; a pool that turns unhealthy
    /// does not, because it is sent first.
    /// </summary>
    /// <param name="before">The keys as they were.</param>
    /// <param name="now">The keys as they are.</param>
    /// <returns><see langword="true"/> when a row overtook another.</returns>
    public static bool IsReordered(ReadOnlySpan<string> before, ReadOnlySpan<string> now)
    {
        int same = before.CommonPrefixLength(now);
        Dictionary<string, int> positions = new(StringComparer.Ordinal);
        for (int i = same; i < before.Length; i++)
        {
            _ = positions.TryAdd(before[i], i);
        }

        int last = -1;
        for (int i = same; i < now.Length && positions.Count > 0; i++)
        {
            if (positions.Remove(now[i], out int position))
            {
                if (position < last)
                {
                    return true;
                }

                last = position;
            }
        }

        return false;
    }

    /// <summary>Puts rows back where they were; new ones go to the end.</summary>
    /// <param name="order">The rows to arrange.</param>
    /// <param name="before">The keys as they were.</param>
    /// <param name="now">The key of each row in <paramref name="order"/>.</param>
    public static void Hold(Span<int> order, ReadOnlySpan<string> before, ReadOnlySpan<string> now)
    {
        Dictionary<string, int> byKey = new(now.Length, StringComparer.Ordinal);
        for (int i = 0; i < now.Length; i++)
        {
            _ = byKey.TryAdd(now[i], i);
        }

        int[] held = new int[order.Length];
        bool[] placed = new bool[order.Length];
        int next = 0;
        foreach (string key in before)
        {
            if (byKey.Remove(key, out int position))
            {
                held[next++] = order[position];
                placed[position] = true;
            }
        }

        for (int i = 0; i < placed.Length; i++)
        {
            if (!placed[i])
            {
                held[next++] = order[i];
            }
        }

        held.CopyTo(order);
    }

    private static int COMPARE(ReportNode? left, ReportNode? right, bool descending)
    {
        if (left is null || left.Kind == ReportNodeKind.Null)
        {
            return right is null || right.Kind == ReportNodeKind.Null ? 0 : 1;
        }

        if (right is null || right.Kind == ReportNodeKind.Null)
        {
            return -1;
        }

        int result = IS_NUMERIC(left) && IS_NUMERIC(right)
            ? left.Number.CompareTo(right.Number)
            : string.Compare(SORT_TEXT(left), SORT_TEXT(right), StringComparison.OrdinalIgnoreCase);

        return descending ? -result : result;
    }

    private static bool IS_NUMERIC(ReportNode node) => node.Kind is ReportNodeKind.Number or ReportNodeKind.Boolean;

    private static string SORT_TEXT(ReportNode node) => node.Kind switch
    {
        ReportNodeKind.String => node.Text ?? string.Empty,
        ReportNodeKind.Object or ReportNodeKind.Array => node.Children.Count.ToString(CultureInfo.InvariantCulture),
        _ => node.Number.ToString(CultureInfo.InvariantCulture),
    };
}
