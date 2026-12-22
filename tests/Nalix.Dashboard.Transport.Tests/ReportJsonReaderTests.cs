// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.TestKit;

namespace Nalix.Dashboard.Transport.Tests;

/// <summary>
/// Tests for <see cref="ReportJsonReader"/>.
/// </summary>
public sealed class ReportJsonReaderTests
{
    [Fact]
    public void Parse_NestedPayload_BuildsTree()
    {
        ReportNode root = ReportFixtures.Parse("""{"Dispatch":{"Running":true,"TotalPackets":42,"Type":"x","Gone":null,"Items":[1,{"Name":"a"}]}}""");

        ReportNode dispatch = root.Get("Dispatch")!;
        Assert.Equal(ReportNodeKind.Object, dispatch.Kind);
        Assert.Equal(ReportNodeKind.Boolean, dispatch.Get("Running")!.Kind);
        Assert.True(root.TryGetNumber("Dispatch.TotalPackets", out double packets), "number path resolves");
        Assert.Equal(42, packets, 0);
        Assert.Equal("x", dispatch.Get("Type")!.Text);
        Assert.Equal(ReportNodeKind.Null, dispatch.Get("Gone")!.Kind);

        ReportNode items = dispatch.Get("Items")!;
        Assert.Equal(2, items.Children.Count);
        Assert.Equal("1", items.Children[1].Name);
        Assert.Equal("a", items.Children[1].Get("Name")!.Text);
    }

    [Fact]
    public void Parse_RepeatedNames_ReuseCachedStrings()
    {
        ReportJsonReader reader = new();
        byte[] json = Encoding.UTF8.GetBytes("""{"TotalConnections":1}""");
        ReportNode first = reader.Parse(json);
        ReportNode second = reader.Parse(json);
        Assert.True(ReferenceEquals(first.Children[0].Name, second.Children[0].Name), "property name string is cached across parses");
    }

    [Fact]
    public void Parse_EmptyPayload_ReturnsEmptyObject()
    {
        ReportNode root = new ReportJsonReader().Parse([]);
        Assert.Equal(ReportNodeKind.Object, root.Kind);
        Assert.Empty(root.Children);
    }

    [Fact]
    public void Parse_ItemsThatDiffer_KeepTheirOwnNamesAndValues()
    {
        ReportNode root = ReportFixtures.Parse("""{"L":[{"A":1,"B":-2.5,"C":{"X":[1,2]}},{"A":123456789012345678,"Bb":3e2,"C":null},[],{"\u0041":7,"B":true}]}""");
        IReadOnlyList<ReportNode> items = root.Get("L")!.Children;

        Assert.Equal(-2.5, items[0].Get("B")!.Number, 0);
        Assert.Equal(2, items[0].Find("C.X")!.Children.Count);
        Assert.Equal(123456789012345678d, items[1].Get("A")!.Number, 0);
        Assert.Equal(300, items[1].Get("Bb")!.Number, 0);
        Assert.Null(items[1].Get("B"));
        Assert.Empty(items[2].Children);
        Assert.Equal(7, items[3].Get("A")!.Number, 0);
        Assert.Equal(ReportNodeKind.Boolean, items[3].Get("B")!.Kind);
    }
}
