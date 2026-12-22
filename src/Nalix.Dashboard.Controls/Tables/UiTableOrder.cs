// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Controls.Tables;

/// <summary>
/// The rows of a <c>UiTable</c> in the order they are shown: searched, sorted, and held still while somebody reads them.
/// </summary>
internal sealed class UiTableOrder
{
    private IReadOnlyList<ReportNode> _rows = [];
    private int[] _order = [];
    private UiTableColumns _columns = UiTableColumns.None;

    /// <summary>Gets the rows received.</summary>
    public IReadOnlyList<ReportNode> Rows => _rows;

    /// <summary>Gets the number of rows that match the search.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the column the rows are sorted by.</summary>
    public string? SortColumn { get; private set; }

    /// <summary>Gets a value indicating whether the largest value comes first.</summary>
    public bool IsDescending { get; private set; }

    /// <summary>Gets the search text.</summary>
    public string Filter { get; private set; } = string.Empty;

    /// <summary>Gets the row at a position.</summary>
    /// <param name="position">The position, 0 for the first row on screen.</param>
    /// <returns>The row.</returns>
    public ReportNode Row(int position) => _rows[_order[position]];

    /// <summary>Gets what identifies the row at a position across samples.</summary>
    /// <param name="position">The position.</param>
    /// <returns>The key; two rows of a list may share one.</returns>
    public string Key(int position) => KEY(Row(position));

    /// <summary>Takes the rows of a new sample.</summary>
    /// <param name="rows">The rows.</param>
    /// <param name="columns">Their columns.</param>
    /// <param name="hold">Whether the rows have to stay in the order they are in.</param>
    public void SetRows(IReadOnlyList<ReportNode> rows, UiTableColumns columns, bool hold)
    {
        IReadOnlyList<ReportNode> before = _rows;
        ReadOnlySpan<int> orderBefore = _order.AsSpan(0, Count);
        _rows = rows;
        _columns = columns;

        // A new array, because the previous order is still needed.
        _order = new int[rows.Count];
        ARRANGE();
        if (hold && (SortColumn is not null || IS_REORDERED(before, orderBefore)))
        {
            HOLD(before, orderBefore);
        }
    }

    /// <summary>Sorts by a column, or turns the order around when it is sorted by it already.</summary>
    /// <param name="column">The column name.</param>
    public void SortBy(string column)
    {
        IsDescending = string.Equals(SortColumn, column, StringComparison.Ordinal) && !IsDescending;
        SortColumn = column;
        ARRANGE();
    }

    /// <summary>Keeps only the rows with a text that contains <paramref name="filter"/>.</summary>
    /// <param name="filter">The search text; blank for all rows.</param>
    public void Search(string filter)
    {
        Filter = filter;
        ARRANGE();
    }

    /// <summary>Finds a row by its key.</summary>
    /// <param name="key">The key.</param>
    /// <param name="near">Where it was. The search starts there, because rows seldom move far.</param>
    /// <returns>Its position, or <paramref name="near"/> when it is gone, within the rows there are.</returns>
    public int Find(string key, int near)
    {
        for (int distance = 0; distance < Count; distance++)
        {
            int below = near + distance;
            int above = near - distance;
            if (below < Count && string.Equals(KEY(Row(below)), key, StringComparison.Ordinal))
            {
                return below;
            }

            if (above >= 0 && above < Count && string.Equals(KEY(Row(above)), key, StringComparison.Ordinal))
            {
                return above;
            }
        }

        return Math.Clamp(near, 0, Math.Max(0, Count - 1));
    }

    private string KEY(ReportNode row) => _columns.IsNamed ? row.Name : MetricPaths.ItemKey(row);

    private void ARRANGE()
    {
        Count = 0;
        string filter = Filter.Trim();
        for (int i = 0; i < _rows.Count; i++)
        {
            if (filter.Length == 0 || MATCHES(_rows[i], filter))
            {
                _order[Count++] = i;
            }
        }

        int column = SortColumn is null ? -1 : Array.IndexOf(_columns.Names, SortColumn);
        if (column < 0)
        {
            return;
        }

        ReportNode?[] cells = new ReportNode?[_rows.Count];
        for (int i = 0; i < Count; i++)
        {
            cells[_order[i]] = _columns.Cell(_rows[_order[i]], column);
        }

        bool descending = IsDescending;
        _order.AsSpan(0, Count).Sort((a, b) =>
        {
            int result = COMPARE(cells[a], cells[b], descending);
            return result != 0 ? result : a.CompareTo(b);
        });
    }

    // Rows that come and go leave the others in their order. A pool that turns unhealthy does not: it is sent first.
    private bool IS_REORDERED(IReadOnlyList<ReportNode> before, ReadOnlySpan<int> orderBefore)
    {
        int same = 0;
        while (same < Count && same < orderBefore.Length && string.Equals(KEY(before[orderBefore[same]]), KEY(Row(same)), StringComparison.Ordinal))
        {
            same++;
        }

        Dictionary<string, int> positions = new(StringComparer.Ordinal);
        for (int i = same; i < orderBefore.Length; i++)
        {
            _ = positions.TryAdd(KEY(before[orderBefore[i]]), i);
        }

        int last = -1;
        for (int i = same; i < Count && positions.Count > 0; i++)
        {
            if (positions.Remove(KEY(Row(i)), out int position))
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

    // Puts the rows back where they were; new ones go to the end until the list is sorted again.
    private void HOLD(IReadOnlyList<ReportNode> before, ReadOnlySpan<int> orderBefore)
    {
        Dictionary<string, int> byKey = new(Count, StringComparer.Ordinal);
        for (int i = 0; i < Count; i++)
        {
            _ = byKey.TryAdd(KEY(_rows[_order[i]]), _order[i]);
        }

        int[] held = new int[Count];
        bool[] placed = new bool[_rows.Count];
        int next = 0;
        foreach (int old in orderBefore)
        {
            if (byKey.Remove(KEY(before[old]), out int row))
            {
                held[next++] = row;
                placed[row] = true;
            }
        }

        for (int i = 0; i < Count; i++)
        {
            if (!placed[_order[i]])
            {
                held[next++] = _order[i];
            }
        }

        held.CopyTo(_order, 0);
    }

    private bool MATCHES(ReportNode row, string filter)
    {
        if (_columns.IsNamed && row.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!row.IsContainer)
        {
            return row.Text?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true;
        }

        foreach (ReportNode cell in row.Children)
        {
            if (cell.Text?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true)
            {
                return true;
            }
        }

        return false;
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
