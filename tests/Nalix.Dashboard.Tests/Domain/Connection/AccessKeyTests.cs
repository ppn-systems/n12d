// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Tests.TestSupport;

namespace Nalix.Dashboard.Tests.Domain.Connection;

/// <summary>
/// Tests for AccessKey.
/// </summary>
public sealed class AccessKeyTests
{
    [Test]
    public void TryParse_TrimsAndAcceptsHex_AndNeverPrintsTheKey()
    {
        string hex = new('a', 62);
        Check.True(AccessKey.TryParse($"  {hex}0F ", out AccessKey? key), "well-formed key");
        Check.Equal(hex + "0F", key!.Hex);
        Check.Equal(32, key.ToBytes().Length);
        Check.True(!key.ToString().Contains("aa", StringComparison.Ordinal), "ToString hides the key");
    }

    [Test]
    public void TryParse_RejectsWrongLengthAndNonHex()
    {
        Check.True(!AccessKey.TryParse(null, out _), "null");
        Check.True(!AccessKey.TryParse(new string('a', 63), out _), "short");
        Check.True(!AccessKey.TryParse(new string('g', 64), out _), "not hex");
    }
}
