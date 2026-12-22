// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Controls.Tables;

/// <summary>
/// Finds the columns of a <c>UiTable</c>, whether they are numbers, and how wide they are.
/// </summary>
/// <remarks>Widths only grow, so that columns do not move while someone reads them.</remarks>
internal sealed class UiTableMeasure
{
    /// <summary>The most characters a column makes room for; a longer text is cut off on screen.</summary>
    public const int MaxTextWidth = 48;

    // With a type name goes its namespace, in smaller letters.
    private const int MaxTypeWidth = 88;
    private const double ScopeWidth = 0.85;

    private const int MinNumberWidth = 4;

    // "No" with its dot, or a count of items.
    private const int WordWidth = 8;

    // Shorter texts, such as a state, are columns like any other.
    private const int LongText = 12;

    // Of a longer list, a sample measures this many rows in turn and those in view.
    private const int MeasuredAtOnce = 32;

    private readonly List<string> _names = [];
    private readonly List<Extent> _extents = [];
    private bool[] _seen = [];
    private int _next;
    private int _nameWidth;

    /// <summary>Gets the columns.</summary>
    public UiTableColumns Columns { get; private set; } = UiTableColumns.None;

    /// <summary>Gets the width of each column in characters, the row name first when there is one.</summary>
    public int[] Widths { get; private set; } = [];

    /// <summary>Gets a value indicating whether a cell has a type name, shown with its namespace.</summary>
    public bool HasTypeNames { get; private set; }

    /// <summary>Gets the column that gives way when room is short: the one with the longest text, or -1 when no text is long.</summary>
    public int Widest { get; private set; } = -1;

    /// <summary>Gets how wide a column name is when it may take two lines.</summary>
    /// <param name="name">The name as shown.</param>
    /// <returns>The width in characters.</returns>
    public static int HeadWidth(string name)
    {
        int width = name.Length;
        for (int space = name.IndexOf(' ', StringComparison.Ordinal); space >= 0; space = name.IndexOf(' ', space + 1))
        {
            width = Math.Min(width, Math.Max(space, name.Length - space - 1));
        }

        return width;
    }

    /// <summary>Measures the rows of a new sample.</summary>
    /// <param name="rows">The rows.</param>
    /// <param name="named">Whether they are the properties of an object.</param>
    public void Take(IReadOnlyList<ReportNode> rows, bool named)
    {
        bool isNew = _names.Count == 0 || named != Columns.IsNamed || rows.Count <= MeasuredAtOnce * 2;
        MEASURE(rows, isNew ? 0 : _next, isNew ? rows.Count : _next + MeasuredAtOnce, named, isNew);
    }

    /// <summary>Measures the rows in view, whose turn may not have come yet.</summary>
    /// <param name="rows">The rows in view.</param>
    /// <param name="texts">Whether their texts may be new to the view.</param>
    public void TakeView(IEnumerable<ReportNode> rows, bool texts)
    {
        bool grew = false;
        foreach (ReportNode row in rows)
        {
            grew |= LOOK(row, Columns.IsNamed, Columns.IsScalar, texts);
        }

        if (grew)
        {
            DESCRIBE(Columns.IsNamed, Columns.IsScalar);
        }
    }

    // Looking at every cell of every sample would cost more than drawing the rows, so a long list is measured in full once
    // and then in turn. Taking a type name apart is dearer still: texts are only measured when they are new to the view.
    private void MEASURE(IReadOnlyList<ReportNode> rows, int start, int end, bool named, bool texts)
    {
        if (start == 0)
        {
            Array.Clear(_seen);
        }

        bool isScalar = IS_SCALAR(rows);
        bool grew = named != Columns.IsNamed || isScalar != Columns.IsScalar;
        end = Math.Min(end, rows.Count);
        for (int r = start; r < end; r++)
        {
            grew |= LOOK(rows[r], named, isScalar, texts);
        }

        _next = end < rows.Count ? end : 0;
        if (_next == 0 && rows.Count > 0 && Array.IndexOf(_seen, false, 0, _names.Count) >= 0)
        {
            // A column is gone: start over, so that it does not stay behind empty.
            _names.Clear();
            _extents.Clear();
            grew = true;
            foreach (ReportNode row in rows)
            {
                _ = LOOK(row, named, isScalar, texts: true);
            }
        }

        if (grew)
        {
            DESCRIBE(named, isScalar);
        }
    }

    private static bool IS_SCALAR(IReadOnlyList<ReportNode> rows)
    {
        foreach (ReportNode row in rows)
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
        bool[] isNumber = [.. _extents.Select(static m => m.HasNumbers && !m.HasOthers)];
        if (named != Columns.IsNamed || isScalar != Columns.IsScalar || !names.AsSpan().SequenceEqual(Columns.Names) || !isNumber.AsSpan().SequenceEqual(Columns.IsNumber))
        {
            Columns = new UiTableColumns(names, isNumber, isScalar, named);
        }

        // Names of rows are bold, which takes a little more.
        Widths = named ? [_nameWidth + 2, .. _extents.Select(static m => m.Width)] : [.. _extents.Select(static m => m.Width)];
        Widest = -1;
        int longest = LongText - 1;
        for (int column = 0; column < Widths.Length; column++)
        {
            bool isText = (named && column == 0) || !isNumber[column - (named ? 1 : 0)];
            if (isText && Widths[column] > longest)
            {
                longest = Widths[column];
                Widest = column;
            }
        }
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
            _extents.Add(new Extent());
            Array.Resize(ref _seen, Math.Max(_seen.Length, _names.Count));
        }

        _seen[column] = true;
        Extent extent = _extents[column];
        switch (cell.Kind)
        {
            case ReportNodeKind.Number:
                if (!extent.HasNumbers || cell.Number < extent.Least || cell.Number > extent.Most)
                {
                    extent.Least = Math.Min(extent.Least, cell.Number);
                    extent.Most = Math.Max(extent.Most, cell.Number);
                    grew |= extent.Widen(Math.Max(MinNumberWidth, UiFormat.Auto(name, cell.Number).Length));
                    grew |= !extent.HasNumbers;
                    extent.HasNumbers = true;
                }

                break;

            case ReportNodeKind.Null:
                break;

            default:
                grew |= !extent.HasOthers;
                extent.HasOthers = true;
                if (cell.Kind != ReportNodeKind.String)
                {
                    grew |= extent.Widen(WordWidth);
                }
                else if (texts && cell.Text is { } text)
                {
                    grew |= extent.Widen(TEXT_WIDTH(text));
                }

                break;
        }

        return grew;
    }

    private int TEXT_WIDTH(string text)
    {
        if (UiTypeName.TrySplit(text, out string name, out string scope))
        {
            HasTypeNames = true;
            return Math.Min(name.Length + 2 + (int)Math.Ceiling(scope.Length * ScopeWidth), MaxTypeWidth);
        }

        return Math.Min(UiFormat.Text(text).Length, MaxTextWidth);
    }

    // What a column has held so far.
    private sealed class Extent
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
