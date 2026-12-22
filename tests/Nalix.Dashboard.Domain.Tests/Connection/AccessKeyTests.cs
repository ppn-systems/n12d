// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Connection;

namespace Nalix.Dashboard.Domain.Tests.Connection;

/// <summary>
/// Tests for AccessKey.
/// </summary>
public sealed class AccessKeyTests
{
    [Fact]
    public void TryParse_TrimsAndAcceptsHex_AndNeverPrintsTheKey()
    {
        string hex = new('a', 62);
        Assert.True(AccessKey.TryParse($"  {hex}0F ", out AccessKey? key), "well-formed key");
        Assert.Equal(hex + "0F", key!.Hex);
        Assert.Equal(32, key.ToBytes().Length);
        Assert.False(key.ToString().Contains("aa", StringComparison.Ordinal), "ToString hides the key");
    }

    [Fact]
    public void TryParse_RejectsWrongLengthAndNonHex()
    {
        Assert.False(AccessKey.TryParse(null, out _), "null");
        Assert.False(AccessKey.TryParse(new string('a', 63), out _), "short");
        Assert.False(AccessKey.TryParse(new string('g', 64), out _), "not hex");
    }
}
