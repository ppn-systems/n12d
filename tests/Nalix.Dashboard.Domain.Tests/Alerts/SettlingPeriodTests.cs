// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Alerts;

namespace Nalix.Dashboard.Domain.Tests.Alerts;

/// <summary>
/// Tests for SettlingPeriod.
/// </summary>
public sealed class SettlingPeriodTests
{
    private readonly SettlingPeriod _settling = new(30, TimeSpan.FromSeconds(90));

    public SettlingPeriodTests() => _settling.Restart(0, 1000);

    [Fact]
    public void Observe_SettlesAfterTheFirstSamples_AndAgainAfterReconnecting()
    {
        Assert.True(_settling.Observe(30, 31_000, 1000), "first samples");
        Assert.False(_settling.Observe(31, 32_000, 1000), "settled");
        Assert.True(_settling.Observe(1, 33_000, 1000), "connected again");
        Assert.False(_settling.Observe(31, 63_000, 1000), "settled again");
    }

    [Theory]
    [InlineData(1000, 80_000, false)]
    [InlineData(1000, 100_000, true)]
    [InlineData(60_000, 100_000, false)]
    [InlineData(60_000, 200_000, true)]
    public void Observe_AfterAGap_SettlesAgain(int intervalMs, long pause, bool settles)
    {
        _ = _settling.Observe(50, 50_000, intervalMs);
        Assert.Equal(settles, _settling.Observe(51, 50_000 + pause, intervalMs));
        Assert.False(_settling.Observe(82, 60_000 + pause, intervalMs), "settled");
    }
}
