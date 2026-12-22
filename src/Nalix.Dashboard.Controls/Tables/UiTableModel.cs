// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Controls.Tables;

/// <summary>
/// What a <c>UiTable</c> shows: its columns, the order of its rows, and which of them are drawn.
/// </summary>
/// <remarks>
/// A list with more than <see cref="WindowFrom"/> rows is windowed: only the rows in view and a few around them exist
/// in the page. That needs rows of one height and columns of a known width, so the widths are kept here, and they only grow.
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

    // Of a longer list, a sample measures this many rows in turn and those in view.
    private const int MeasuredAtOnce = 32;

    /// <summary>The most characters a column makes room for; a longer text is cut off on screen.</summary>
    public const int MaxTextWidth = 48;
    private const int MinNumberWidth = 6;

    private readonly List<string> _names = [];
    private readonly List<Measure> _measures = [];
    private IReadOnlyList<ReportNode> _rows = [];
    private int[] _order = [];
    private bool[] _seen = [];
    private int _next;
    private int _top;
    private int _visible = Margin;
    private int _nameWidth;
    private bool _focused;
    private string _filter = string.Empty;

    /// <summary>Gets the columns.</summary>
    public UiTableColumns Columns { get; private set; } = UiTableColumns.None;

    /// <summary>Gets the width of each column in characters, the row name first when there is one.</summary>
    public int[] Widths { get; private set; } = [];

    /// <summary>Gets a value indicating whether a cell has a type name, shown on two lines.</summary>
    public bool HasTypeNames { get; private set; }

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

        IReadOnlyList<ReportNode> before = _rows;
        int[] orderBefore = _order;
        int countBefore = Count;
        string? anchor = _top > 0 && _top < countBefore ? KEY(before[orderBefore[_top]]) : null;

        _rows = rows;
        IsWindowed |= rows.Count > WindowFrom;
        IsSearchable |= rows.Count > SearchFrom;
        bool isNew = _names.Count == 0 || named != Columns.IsNamed || rows.Count <= MeasuredAtOnce * 2;
        MEASURE(isNew ? 0 : _next, isNew ? rows.Count : _next + MeasuredAtOnce, named, isNew);
        ARRANGE();
        if (IsHeld && (SortColumn is not null || IS_REORDERED(before, orderBefore.AsSpan(0, countBefore))))
        {
            HOLD(before, orderBefore.AsSpan(0, countBefore));
        }

        int moved = anchor is null ? 0 : FIND(anchor, _top) - _top;
        _top += moved;
        bool changed = PLACE(force: true);
        MEASURE_VIEW(changed || rows.Count != before.Count);
        return moved;
    }

    /// <summary>Forgets everything about the list, because another one takes its place.</summary>
    public void Reset()
    {
        _names.Clear();
        _measures.Clear();
        _rows = [];
        _order = [];
        _next = 0;
        _top = 0;
        _nameWidth = 0;
        _focused = false;
        _filter = string.Empty;
        Columns = UiTableColumns.None;
        Widths = [];
        Count = 0;
        SortColumn = null;
        IsDescending = false;
        HasTypeNames = false;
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
        else
        {
            // The caller may still need the previous order.
            _order = (int[])_order.Clone();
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

        ReportNode?[] cells = new ReportNode?[_rows.Count];
        for (int i = 0; i < Count; i++)
        {
            cells[_order[i]] = Columns.Cell(_rows[_order[i]], column);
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

    // Finds the columns, whether they are numbers, and how wide they are. Looking at every cell of every sample would
    // cost more than drawing the rows, so a long list is measured in full once and then in turn. Taking a type name apart
    // is dearer still: texts are only measured when they are new to the view.
    private void MEASURE(int start, int end, bool named, bool texts)
    {
        if (start == 0)
        {
            Array.Clear(_seen);
        }

        bool isScalar = IS_SCALAR();
        bool grew = named != Columns.IsNamed || isScalar != Columns.IsScalar;
        end = Math.Min(end, _rows.Count);
        for (int r = start; r < end; r++)
        {
            grew |= LOOK(_rows[r], named, isScalar, texts);
        }

        _next = end < _rows.Count ? end : 0;
        if (_next == 0 && _rows.Count > 0 && Array.IndexOf(_seen, false, 0, _names.Count) >= 0)
        {
            // A column is gone: start over, so that it does not stay behind empty.
            _names.Clear();
            _measures.Clear();
            grew = true;
            foreach (ReportNode row in _rows)
            {
                _ = LOOK(row, named, isScalar, texts: true);
            }
        }

        if (grew)
        {
            DESCRIBE(named, isScalar);
        }
    }

    private void MEASURE_VIEW(bool texts)
    {
        bool grew = false;
        for (int position = First; IsWindowed && position < End; position++)
        {
            grew |= LOOK(Row(position), Columns.IsNamed, Columns.IsScalar, texts);
        }

        if (grew)
        {
            DESCRIBE(Columns.IsNamed, Columns.IsScalar);
        }
    }

    private bool IS_SCALAR()
    {
        foreach (ReportNode row in _rows)
        {
            if (row.Kind == ReportNodeKind.Object)
            {
                return false;
            }
        }

        return true;
    }

    private void DESCRIBE(bool named, bool isScalar)
    {
        string[] names = [.. _names];
        bool[] isNumber = [.. _measures.Select(static m => m.HasNumbers && !m.HasOthers)];
        if (named != Columns.IsNamed || isScalar != Columns.IsScalar || !names.AsSpan().SequenceEqual(Columns.Names) || !isNumber.AsSpan().SequenceEqual(Columns.IsNumber))
        {
            Columns = new UiTableColumns(names, isNumber, isScalar, named);
        }

        Widths = named ? [_nameWidth, .. _measures.Select(static m => m.Width)] : [.. _measures.Select(static m => m.Width)];
    }

    private bool LOOK(ReportNode row, bool named, bool isScalar, bool texts)
    {
        bool grew = named && row.Name.Length > _nameWidth && _nameWidth < MaxTextWidth;
        if (grew)
        {
            _nameWidth = Math.Min(row.Name.Length, MaxTextWidth);
        }

        if (isScalar)
        {
            return LOOK(0, "Value", row, texts) || grew;
        }

        if (row.Kind == ReportNodeKind.Object)
        {
            IReadOnlyList<ReportNode> cells = row.Children;
            for (int c = 0; c < cells.Count; c++)
            {
                grew |= LOOK(c, cells[c].Name, cells[c], texts);
            }
        }

        return grew;
    }

    private bool LOOK(int guess, string name, ReportNode cell, bool texts)
    {
        int column = guess < _names.Count && string.Equals(_names[guess], name, StringComparison.Ordinal) ? guess : _names.IndexOf(name);
        bool grew = column < 0;
        if (grew)
        {
            column = _names.Count;
            _names.Add(name);
            _measures.Add(new Measure());
            Array.Resize(ref _seen, Math.Max(_seen.Length, _names.Count));
        }

        _seen[column] = true;
        Measure measure = _measures[column];
        switch (cell.Kind)
        {
            case ReportNodeKind.Number:
                if (!measure.HasNumbers || cell.Number < measure.Least || cell.Number > measure.Most)
                {
                    measure.Least = Math.Min(measure.Least, cell.Number);
                    measure.Most = Math.Max(measure.Most, cell.Number);
                    grew |= measure.Widen(Math.Max(MinNumberWidth, UiFormat.Auto(name, cell.Number).Length));
                    grew |= !measure.HasNumbers;
                    measure.HasNumbers = true;
                }

                break;

            case ReportNodeKind.Null:
                break;

            default:
                grew |= !measure.HasOthers;
                measure.HasOthers = true;
                if (texts && cell.Text is { } text)
                {
                    grew |= measure.Widen(TEXT_WIDTH(text));
                }

                break;
        }

        return grew;
    }

    private int TEXT_WIDTH(string text)
    {
        if (UiTypeName.TrySplit(text, out string name, out _))
        {
            HasTypeNames = true;
            return Math.Min(Math.Max(name.Length, MaxTextWidth / 2), MaxTextWidth);
        }

        return Math.Min(UiFormat.Text(text).Length, MaxTextWidth);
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

    // What a column has held so far.
    private sealed class Measure
    {
        public bool HasNumbers { get; set; }

        public bool HasOthers { get; set; }

        public double Least { get; set; } = double.PositiveInfinity;

        public double Most { get; set; } = double.NegativeInfinity;

        public int Width { get; private set; } = 4;

        public bool Widen(int width)
        {
            bool wider = width > Width;
            Width = Math.Max(Width, width);
            return wider;
        }
    }
}
