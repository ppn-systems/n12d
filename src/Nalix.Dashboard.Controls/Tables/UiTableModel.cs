// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Controls.Tables;

/// <summary>
/// What a <c>UiTable</c> shows: its columns, the order of its rows, and which of them are drawn.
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
    private UiTableOrder _order = new();
    private int _top;
    private int _visible = Margin;
    private bool _focused;

    /// <summary>Gets the columns.</summary>
    public UiTableColumns Columns => _measure.Columns;

    /// <summary>Gets the width of each column in characters, the row name first when there is one.</summary>
    public int[] Widths => _measure.Widths;

    /// <summary>Gets the column that gives way when room is short, or -1.</summary>
    public int Widest => _measure.Widest;

    /// <summary>Gets a value indicating whether a cell has a type name, shown on two lines.</summary>
    public bool HasTypeNames => _measure.HasTypeNames;

    /// <summary>Gets the number of rows received.</summary>
    public int Total => _order.Rows.Count;

    /// <summary>Gets the number of rows that match the search.</summary>
    public int Count => _order.Count;

    /// <summary>Gets a value indicating whether only the rows in view are drawn.</summary>
    public bool IsWindowed { get; private set; }

    /// <summary>Gets a value indicating whether the list is long enough to be searched.</summary>
    public bool IsSearchable { get; private set; }

    /// <summary>Gets the first row drawn.</summary>
    public int First { get; private set; }

    /// <summary>Gets the end of the rows drawn, exclusive.</summary>
    public int End { get; private set; }

    /// <summary>Gets the column the rows are sorted by.</summary>
    public string? SortColumn => _order.SortColumn;

    /// <summary>Gets a value indicating whether the largest value comes first.</summary>
    public bool IsDescending => _order.IsDescending;

    /// <summary>Gets the search text.</summary>
    public string Filter => _order.Filter;

    // The order holds still while someone reads further down, or has the focus on a cell.
    private bool IsHeld => _top > 0 || _focused;

    /// <summary>Gets the row at a position.</summary>
    /// <param name="position">The position, 0 for the first row on screen.</param>
    /// <returns>The row.</returns>
    public ReportNode Row(int position) => _order.Row(position);

    /// <summary>Gets what identifies the row at a position across samples.</summary>
    /// <param name="position">The position.</param>
    /// <returns>The key; two rows of a list may share one.</returns>
    public string Key(int position) => _order.Key(position);

    /// <summary>Takes the rows of a new sample.</summary>
    /// <param name="rows">The rows.</param>
    /// <param name="named">Whether they are the properties of an object.</param>
    /// <returns>How many rows the one at the top of the view moved down, so that the view can follow it.</returns>
    public int SetRows(IReadOnlyList<ReportNode> rows, bool named)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (ReferenceEquals(rows, _order.Rows) && named == Columns.IsNamed)
        {
            return 0;
        }

        int before = Total;
        string? anchor = _top > 0 && _top < Count ? Key(_top) : null;
        IsWindowed |= rows.Count > WindowFrom;
        IsSearchable |= rows.Count > SearchFrom;
        _measure.Take(rows, named);
        _order.SetRows(rows, Columns, IsHeld);

        int moved = anchor is null ? 0 : _order.Find(anchor, _top) - _top;
        _top += moved;
        bool changed = PLACE(force: true);
        MEASURE_VIEW(changed || rows.Count != before);
        return moved;
    }

    /// <summary>Forgets everything about the list, because another one takes its place.</summary>
    public void Reset()
    {
        _measure = new UiTableMeasure();
        _order = new UiTableOrder();
        _top = 0;
        _focused = false;
        IsWindowed = false;
        IsSearchable = false;
    }

    /// <summary>Sorts by a column, or turns the order around when it is sorted by it already. The view returns to the top.</summary>
    /// <param name="column">The column name.</param>
    public void SortBy(string column)
    {
        _order.SortBy(column);
        SHOW_TOP();
    }

    /// <summary>Keeps only the rows with a text that contains <paramref name="filter"/>. The view returns to the top.</summary>
    /// <param name="filter">The search text; blank for all rows.</param>
    public void Search(string filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        _order.Search(filter);
        SHOW_TOP();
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

    private void SHOW_TOP()
    {
        _top = 0;
        _ = PLACE(force: true);
        MEASURE_VIEW(texts: true);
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

    private void MEASURE_VIEW(bool texts)
    {
        if (IsWindowed)
        {
            _measure.TakeView(Enumerable.Range(First, End - First).Select(Row), texts);
        }
    }
}
