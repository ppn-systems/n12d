// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Controls.Tables;

/// <summary>
/// Finds the columns of a table and how wide they are. Widths only grow, so that nothing moves while rows are read.
/// </summary>
internal sealed class UiTableMeasure
{
    /// <summary>The most characters a column makes room for; a longer text is cut off on screen.</summary>
    public const int MaxTextWidth = 48;

    // Of a longer list, a sample measures this many rows in turn and those in view.
    private const int MeasuredAtOnce = 32;
    private const int MinNumberWidth = 6;

    private readonly List<string> _names = [];
    private readonly List<Span> _measures = [];
    private bool[] _seen = [];
    private int _next;
    private int _nameWidth;

    /// <summary>Gets the columns.</summary>
    public UiTableColumns Columns { get; private set; } = UiTableColumns.None;

    /// <summary>Gets the width of each column in characters, the row name first when there is one.</summary>
    public int[] Widths { get; private set; } = [];

    /// <summary>Gets a value indicating whether a cell has a type name, shown on two lines.</summary>
    public bool HasTypeNames { get; private set; }

    /// <summary>Makes room for the rows that are drawn.</summary>
    /// <param name="rows">The rows drawn.</param>
    /// <param name="texts">Whether some of them are new to the view.</param>
    public void MeasureDrawn(IEnumerable<ReportNode> rows, bool texts)
    {
        ArgumentNullException.ThrowIfNull(rows);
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

    /// <summary>
    /// Finds the columns, whether they are numbers, and how wide they are. Looking at every cell of every sample would cost
    /// more than drawing the rows, so a long list is measured in full once and then in turn. Taking a type name apart is
    /// dearer still: texts are only measured when they are new to the view.
    /// </summary>
    /// <param name="rows">The rows of the sample.</param>
    /// <param name="named">Whether they are the properties of an object.</param>
    public void Measure(IReadOnlyList<ReportNode> rows, bool named)
    {
        ArgumentNullException.ThrowIfNull(rows);
        bool inFull = _names.Count == 0 || named != Columns.IsNamed || rows.Count <= MeasuredAtOnce * 2;
        MEASURE(rows, inFull ? 0 : _next, inFull ? rows.Count : _next + MeasuredAtOnce, named, inFull);
    }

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
            _measures.Clear();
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
            _measures.Add(new Span());
            Array.Resize(ref _seen, Math.Max(_seen.Length, _names.Count));
        }

        _seen[column] = true;
        Span measure = _measures[column];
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

    // What a column has held so far.
    private sealed class Span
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
