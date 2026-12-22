// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Controls.Tables;

namespace Nalix.Dashboard.Controls.Tests.Tables;

/// <summary>
/// Tests for <see cref="UiTypeName"/>.
/// </summary>
public sealed class UiTypeNameTests
{
    [Theory]
    [InlineData("Shop.Orders.OrderPacket", "OrderPacket", "Shop.Orders")]
    [InlineData("Shop.Orders.Outer+Inner", "Outer.Inner", "Shop.Orders")]
    [InlineData("Shop.Pool`1[[Shop.Orders.OrderPacket, Shop, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null]]", "Pool<OrderPacket>", "Shop")]
    [InlineData("Shop.Map`2[[System.Int32, X, Version=1],[Shop.Pool`1[[System.Byte[], X]], Shop, Version=1]]", "Map<Int32, Pool<Byte[]>>", "Shop")]
    [InlineData("Shop.Orders.OrderPacket[]", "OrderPacket[]", "Shop.Orders")]
    [InlineData("Shop.Broken`1[[Shop.Orders", "Broken<Orders>", "Shop")]
    public void TrySplit_TypeName_GivesShortNameAndNamespace(string text, string name, string scope)
    {
        Assert.True(UiTypeName.TrySplit(text, out string actualName, out string actualScope), text);
        Assert.Equal(name, actualName);
        Assert.Equal(scope, actualScope);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Return")]
    [InlineData("10.0.0.1:5000")]
    [InlineData("node-1.example.com")]
    [InlineData("example.com")]
    [InlineData("hub.throughput.cleanup.02B609F9")]
    [InlineData("Took 1.5 ms. Done")]
    [InlineData("[[")]
    public void TrySplit_AnythingElse_IsLeftAlone(string text) => Assert.False(UiTypeName.TrySplit(text, out _, out _), text);
}
