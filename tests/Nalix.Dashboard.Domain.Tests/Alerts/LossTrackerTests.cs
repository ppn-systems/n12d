// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Alerts;

namespace Nalix.Dashboard.Domain.Tests.Alerts;

/// <summary>
/// Tests for LossTracker.
/// </summary>
public sealed class LossTrackerTests
{
    private static readonly DateTimeOffset s_start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly LossTracker _loss = new(TimeSpan.FromSeconds(30));

    [Fact]
    public void Observe_ALossThatStays_IsToldOnce_AndSoIsItsEnd()
    {
        Assert.Equal(LossNews.None, Lost(0));
        Assert.Equal(LossNews.None, Lost(29));
        Assert.Equal(LossNews.Lost, Lost(35));
        Assert.Equal(TimeSpan.FromSeconds(35), _loss.Lasted);
        Assert.Equal(LossNews.None, Lost(60));
        Assert.Equal(LossNews.Restored, Open(90));
        Assert.Equal(TimeSpan.FromSeconds(90), _loss.Lasted);
        Assert.Equal(LossNews.None, Open(91));
    }

    [Fact]
    public void Observe_AShortLoss_IsNotNews()
    {
        Assert.Equal(LossNews.None, Lost(0));
        Assert.Equal(LossNews.None, Open(20));

        // The next one starts counting again.
        Assert.Equal(LossNews.None, Lost(25));
        Assert.Equal(LossNews.None, Lost(50));
    }

    [Fact]
    public void Observe_WhenTheUserClosesIt_IsNotRestored()
    {
        _ = Lost(0);
        _ = Lost(35);
        Assert.Equal(LossNews.None, _loss.Observe(isLost: false, isOpen: false, isWatched: false, s_start.AddSeconds(40)));
    }

    [Fact]
    public void Dismiss_ALossTheUserSaw_IsNotNews_ButAFreshOneStillIs()
    {
        _ = _loss.Observe(isLost: true, isOpen: false, isWatched: true, s_start);
        _loss.Dismiss(s_start.AddSeconds(5));
        Assert.Equal(LossNews.Lost, Lost(31));
        _loss.Dismiss(s_start.AddSeconds(40));
        Assert.Equal(LossNews.None, Lost(50));
        Assert.Equal(LossNews.None, Open(60));
    }

    private LossNews Lost(int second) => _loss.Observe(isLost: true, isOpen: false, isWatched: false, s_start.AddSeconds(second));

    private LossNews Open(int second) => _loss.Observe(isLost: false, isOpen: true, isWatched: false, s_start.AddSeconds(second));
}
