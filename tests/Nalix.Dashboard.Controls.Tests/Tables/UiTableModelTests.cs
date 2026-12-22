// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Controls.Tables;
using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Controls.Tests.Tables;

/// <summary>
/// Tests for <see cref="UiTableModel"/>.
/// </summary>
public sealed class UiTableModelTests
{
    [Fact]
    public void LongList_OnlyTheRowsAroundTheViewAreDrawn()
    {
        UiTableModel model = Model(1300);
        Assert.True(model.IsWindowed, "windowed");
        Assert.Equal(0, model.First);
        Assert.InRange(model.End, 12, 40);

        Assert.True(model.SetView(600, 11, false), "other rows");
        Assert.InRange(600 - model.First, 8, 20);
        Assert.InRange(model.End - 611, 8, 20);
        Assert.False(model.SetView(601, 11, false), "one row further needs no drawing");

        _ = model.SetView(1299, 11, false);
        Assert.Equal(1300, model.End);
    }

    [Fact]
    public void ShortList_IsDrawnInFull()
    {
        UiTableModel model = Model(UiTableModel.WindowFrom);
        Assert.False(model.IsWindowed, "not windowed");
        Assert.Equal(UiTableModel.WindowFrom, model.End);
    }

    [Fact]
    public void SetRows_ReadingFurtherDown_TheRowAtTheTopStaysWhenRowsComeAndGo()
    {
        UiTableModel model = Model(200);
        _ = model.SetView(100, 10, false);
        string top = model.Key(100);

        ReportNode[] rows = [Row("New1", 0), Row("New2", 0), .. Rows(200)];
        Assert.Equal(2, model.SetRows(rows, false));
        Assert.Equal(top, model.Key(102));
        Assert.True(model.First < 102 && model.End > 112, "the rows drawn moved along");

        Assert.Equal(-7, model.SetRows([.. Rows(200).Skip(5)], false));
        Assert.Equal(top, model.Key(95));
    }

    [Fact]
    public void SetRows_AtTheTop_TheListDoesNotScroll()
    {
        UiTableModel model = Model(200);
        Assert.Equal(0, model.SetRows([Row("New", 0), .. Rows(200)], false));
        Assert.Equal("New", model.Key(0));
    }

    [Fact]
    public void Sorted_FollowsTheValuesAtTheTopAndHoldsStillFurtherDown()
    {
        UiTableModel model = Model(100);
        model.SortBy("Gets");
        model.SortBy("Gets");
        Assert.True(model.IsDescending, "the second click turns it around");
        Assert.Equal("P99", model.Key(0));

        // P0 overtakes everything while the view is at the top: it is shown first.
        ReportNode[] rows = Rows(100);
        rows[0] = Row("P0", 1000);
        _ = model.SetRows(rows, false);
        Assert.Equal("P0", model.Key(0));

        // The same further down changes the value and not the order, and a new row waits at the end.
        _ = model.SetView(20, 10, false);
        string[] before = [.. Enumerable.Range(0, 100).Select(model.Key)];
        rows = [Row("New", 5000), .. Rows(100)];
        rows[51] = Row("P50", 9000);
        _ = model.SetRows(rows, false);
        Assert.Equal([.. before, "New"], Enumerable.Range(0, 101).Select(model.Key));

        // Back at the top, the next sample sorts again.
        _ = model.SetView(0, 10, false);
        _ = model.SetRows([.. rows], false);
        Assert.Equal(["P50", "New"], Enumerable.Range(0, 2).Select(model.Key));
    }

    [Fact]
    public void Sorted_WithAFocusedCell_HoldsStill()
    {
        UiTableModel model = Model(10);
        model.SortBy("Gets");
        _ = model.SetView(0, 0, true);
        ReportNode[] rows = Rows(10);
        rows[9] = Row("P9", -1);
        _ = model.SetRows(rows, false);
        Assert.Equal("P0", model.Key(0));
    }

    [Fact]
    public void Unsorted_ARowMovedToTheFrontBySender_WaitsUntilTheReaderIsBackAtTheTop()
    {
        UiTableModel model = Model(100);
        _ = model.SetView(40, 10, false);
        ReportNode[] rows = Rows(100);
        ReportNode[] moved = [rows[40], .. rows[..40], .. rows[41..]];
        Assert.Equal(0, model.SetRows(moved, false));
        Assert.Equal("P40", model.Key(40));
        Assert.Equal("P0", model.Key(0));

        _ = model.SetView(0, 10, false);
        _ = model.SetRows([.. moved], false);
        Assert.Equal("P40", model.Key(0));
    }

    [Fact]
    public void Hold_TwoRowsWithOneKey_KeepsBoth()
    {
        UiTableModel model = new();
        _ = model.SetRows([Row("A", 1), Row("A", 2), Row("B", 3)], false);
        model.SortBy("Gets");
        _ = model.SetView(0, 0, true);
        _ = model.SetRows([Row("A", 1), Row("A", 2), Row("B", 3)], false);
        Assert.Equal([1, 2, 3], Enumerable.Range(0, 3).Select(i => model.Row(i).Get("Gets")!.Number).Order());
    }

    [Fact]
    public void Search_FindsPartOfANameAndReturnsToTheTop()
    {
        UiTableModel model = Model(1300);
        _ = model.SetView(900, 11, false);
        model.Search(" p129 ");
        Assert.Equal(11, model.Count);
        Assert.Equal(1300, model.Total);
        Assert.Equal((0, 11), (model.First, model.End));
        Assert.True(model.IsWindowed, "the layout does not change while typing");

        _ = model.SetRows(Rows(1300), false);
        Assert.Equal(11, model.Count);
        model.Search("nothing like this");
        Assert.Equal(0, model.Count);
        model.Search(string.Empty);
        Assert.Equal(1300, model.Count);
    }

    [Fact]
    public void Columns_StayTheSameObjectUntilTheyChange()
    {
        UiTableModel model = Model(300);
        UiTableColumns columns = model.Columns;
        Assert.Equal(["Type", "Gets"], columns.Names);
        Assert.Equal([false, true], columns.IsNumber);

        _ = model.SetRows(Rows(300), false);
        Assert.Same(columns, model.Columns);

        // A property that appears far down the list is found within a few samples.
        ReportNode[] rows = Rows(300);
        rows[250] = ReportNode.CreateObject("250", [ReportNode.CreateString("Type", "P250"), ReportNode.CreateNumber("Gets", 1), ReportNode.CreateNumber("Late", 1)]);
        for (int sample = 0; sample < 12; sample++)
        {
            _ = model.SetRows([.. rows], false);
        }

        Assert.Equal(["Type", "Gets", "Late"], model.Columns.Names);

        for (int sample = 0; sample < 24; sample++)
        {
            _ = model.SetRows(Rows(300), false);
        }

        Assert.Equal(["Type", "Gets"], model.Columns.Names);
    }

    [Fact]
    public void Scalars_AreOneColumn()
    {
        UiTableModel model = new();
        _ = model.SetRows([ReportNode.CreateNumber("0", 5), ReportNode.CreateNumber("1", 6)], false);
        Assert.Equal(["Value"], model.Columns.Names);
        Assert.Equal(6, model.Columns.Cell(model.Row(1), 0)!.Number, 0);
    }

    private static UiTableModel Model(int count)
    {
        UiTableModel model = new();
        _ = model.SetRows(Rows(count), false);
        return model;
    }

    private static ReportNode[] Rows(int count) => [.. Enumerable.Range(0, count).Select(static i => Row("P" + i, i))];

    private static ReportNode Row(string type, double gets)
        => ReportNode.CreateObject("0", [ReportNode.CreateString("Type", type), ReportNode.CreateNumber("Gets", gets)]);
}
