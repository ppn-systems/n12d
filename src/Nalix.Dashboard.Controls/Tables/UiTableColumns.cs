// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Controls.Tables;

/// <summary>
/// The columns of a table. A new instance means that they changed, so rows and header compare it by reference.
/// </summary>
/// <param name="Names">The property names; one column called <c>Value</c> for a list of scalars.</param>
/// <param name="IsNumber">Whether each column has only numbers.</param>
/// <param name="IsScalar">Whether a row is itself the value.</param>
/// <param name="IsNamed">Whether rows start with their own property name.</param>
public sealed record UiTableColumns(string[] Names, bool[] IsNumber, bool IsScalar, bool IsNamed)
{
    /// <summary>Gets a table without columns.</summary>
    public static UiTableColumns None { get; } = new([], [], false, false);

    /// <summary>Gets the cell of a row.</summary>
    /// <param name="row">The row.</param>
    /// <param name="column">The column index.</param>
    /// <returns>The cell, or <see langword="null"/> when the row does not have it.</returns>
    public ReportNode? Cell(ReportNode row, int column)
    {
        if (IsScalar)
        {
            return row;
        }

        // Rows of one list nearly always have the same properties in the same order.
        IReadOnlyList<ReportNode> cells = row.Children;
        string name = Names[column];
        if (column < cells.Count && string.Equals(cells[column].Name, name, StringComparison.Ordinal))
        {
            return row.Kind == ReportNodeKind.Object ? cells[column] : null;
        }

        return row.Kind == ReportNodeKind.Object ? row.Get(name) : null;
    }
}
