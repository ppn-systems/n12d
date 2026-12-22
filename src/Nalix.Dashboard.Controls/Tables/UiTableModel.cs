// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Controls.Tables;

/// <summary>
/// What a <c>UiTable</c> shows: which rows match the search, and which of them are drawn.
/// </summary>
/// <remarks>
/// A list with more than <see cref="WindowFrom"/> rows is windowed: only the rows in view and a few around them exist
/// in the page. That needs rows of one height and columns of a known width, which <see cref="UiTableMeasure"/> finds.
/// While the reader is somewhere down the list, a sample changes the values and never the order under their eyes.
/// </remarks>
internal sealed class UiTableModel
{
    /// <summary>The number of rows above which only those in view are drawn.</summary>
    public const int WindowFrom = 50;

    /// <summary>The number of rows above which a list can be searched.</summary>
    public const int SearchFrom = 20;

    // Rows drawn above and below the view, and how few may be left before the window moves.
    private const int Margin = 12;
    private const int MinMargin = 8;

    private UiTableMeasure _measure = new();
    private IReadOnlyList<ReportNode> _rows = [];
    private int[] _order = [];
    private int _top;
    private int _visible = Margin;
    private bool _focused;
    private string _filter = string.Empty;

    /// <summary>Gets the columns.</summary>
    public UiTableColumns Columns => _measure.Columns;

    /// <summary>Gets the width of each column in characters, the row name first when there is one.</summary>
    public int[] Widths => _measure.Widths;

    /// <summary>Gets a value indicating whether a cell has a type name, shown on two lines.</summary>
    public bool HasTypeNames => _measure.HasTypeNames;

    /// <summary>Gets the number of rows received.</summary>
    public int Total => _rows.Count;

    /// <summary>Gets the number of rows that match the search.</summary>
    public int Count { get; private set; }

    /// <summary>Gets a value indicating whether only the rows in view are drawn.</summary>
    public bool IsWindowed { get; private set; }

    /// <summary>Gets a value indicating whether the list is long enough to be searched.</summary>
    public bool IsSearchable { get; private set; }

    /// <summary>Gets the first row drawn.</summary>
    public int First { get; private set; }

    /// <summary>Gets the end of the rows drawn, exclusive.</summary>
    public int End { get; private set; }

    /// <summary>Gets the column the rows are sorted by.</summary>
    public string? SortColumn { get; private set; }

    /// <summary>Gets a value indicating whether the largest value comes first.</summary>
    public bool IsDescending { get; private set; }

    /// <summary>Gets the search text.</summary>
    public string Filter => _filter;

    // The order holds still while someone reads further down, or has the focus on a cell.
    private bool IsHeld => _top > 0 || _focused;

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
    /// <param name="named">Whether they are the properties of an object.</param>
    /// <returns>How many rows the one at the top of the view moved down, so that the view can follow it.</returns>
    public int SetRows(IReadOnlyList<ReportNode> rows, bool named)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (ReferenceEquals(rows, _rows) && named == Columns.IsNamed)
        {
            return 0;
        }

        int countBefore = _rows.Count;
        string[] keysBefore = IsHeld ? KEYS() : [];
        string? anchor = _top > 0 && _top < keysBefore.Length ? keysBefore[_top] : null;

        _rows = rows;
        IsWindowed |= rows.Count > WindowFrom;
        IsSearchable |= rows.Count > SearchFrom;
        _measure.Measure(rows, named);
        ARRANGE();
        if (IsHeld)
        {
            string[] keys = KEYS();
            if (SortColumn is not null || UiTableOrder.IsReordered(keysBefore, keys))
            {
                UiTableOrder.Hold(_order.AsSpan(0, Count), keysBefore, keys);
            }
        }

        int moved = anchor is null ? 0 : FIND(anchor, _top) - _top;
        _top += moved;
        bool changed = PLACE(force: true);
        MEASURE_VIEW(changed || rows.Count != countBefore);
        return moved;
    }

    /// <summary>Forgets everything about the list, because another one takes its place.</summary>
    public void Reset()
    {
        _rows = [];
        _order = [];
        _top = 0;
        _focused = false;
        _filter = string.Empty;
        _measure = new UiTableMeasure();
        Count = 0;
        SortColumn = null;
        IsDescending = false;
        IsWindowed = false;
        IsSearchable = false;
    }

    /// <summary>Sorts by a column, or turns the order around when it is sorted by it already. The view returns to the top.</summary>
    /// <param name="column">The column name.</param>
    public void SortBy(string column)
    {
        IsDescending = string.Equals(SortColumn, column, StringComparison.Ordinal) && !IsDescending;
        SortColumn = column;
        _top = 0;
        ARRANGE();
        _ = PLACE(force: true);
        MEASURE_VIEW(texts: true);
    }

    /// <summary>Keeps only the rows with a text that contains <paramref name="filter"/>. The view returns to the top.</summary>
    /// <param name="filter">The search text; blank for all rows.</param>
    public void Search(string filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        _filter = filter;
        _top = 0;
        ARRANGE();
        _ = PLACE(force: true);
        MEASURE_VIEW(texts: true);
    }

    /// <summary>Moves the view.</summary>
    /// <param name="top">The first row in view.</param>
    /// <param name="visible">The number of rows in view.</param>
    /// <param name="focused">Whether a cell has the focus.</param>
    /// <returns><see langword="true"/> when other rows have to be drawn.</returns>
    public bool SetView(int top, int visible, bool focused)
    {
        _focused = focused;
        _visible = Math.Clamp(visible, 1, 200);
        _top = Math.Clamp(top, 0, Math.Max(0, Count - 1));
        if (!PLACE(force: false))
        {
            return false;
        }

        MEASURE_VIEW(texts: true);
        return true;
    }

    private bool PLACE(bool force)
    {
        int first = 0;
        int end = Count;
        if (IsWindowed)
        {
            bool enough = (First == 0 || _top - First >= MinMargin) && (End == Count || End - _top - _visible >= MinMargin);
            if (!force && enough && _top >= First && _top < End)
            {
                return false;
            }

            first = Math.Clamp(_top - Margin, 0, Count);
            end = Math.Min(Count, _top + _visible + Margin);
        }

        bool changed = first != First || end != End;
        First = first;
        End = end;
        return changed;
    }

    private string[] KEYS()
    {
        string[] keys = new string[Count];
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = KEY(Row(i));
        }

        return keys;
    }

    private string KEY(ReportNode row) => Columns.IsNamed ? row.Name : MetricPaths.ItemKey(row);

    // Looks around the old position first: rows seldom move far.
    private int FIND(string key, int near)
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

    private void ARRANGE()
    {
        if (_order.Length != _rows.Count)
        {
            _order = new int[_rows.Count];
        }

        Count = 0;
        string filter = _filter.Trim();
        for (int i = 0; i < _rows.Count; i++)
        {
            if (filter.Length == 0 || MATCHES(_rows[i], filter))
            {
                _order[Count++] = i;
            }
        }

        int column = SortColumn is null ? -1 : Array.IndexOf(Columns.Names, SortColumn);
        if (column < 0)
        {
            return;
        }

        UiTableOrder.Sort(_order.AsSpan(0, Count), _rows, Columns, column, IsDescending);
    }

    private bool MATCHES(ReportNode row, string filter)
    {
        if (Columns.IsNamed && row.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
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

    private void MEASURE_VIEW(bool texts)
    {
        if (IsWindowed)
        {
            _measure.MeasureDrawn(Enumerable.Range(First, End - First).Select(Row), texts);
        }
    }
}
