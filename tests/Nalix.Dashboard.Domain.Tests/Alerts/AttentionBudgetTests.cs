// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Alerts;

namespace Nalix.Dashboard.Domain.Tests.Alerts;

/// <summary>
/// Tests for AttentionBudget.
/// </summary>
public sealed class AttentionBudgetTests
{
    private static readonly DateTimeOffset s_start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly AttentionBudget _budget = new(TimeSpan.FromMinutes(1), 3);

    [Fact]
    public void Ask_SoonAfterALoudOne_IsSilent()
        => Assert.Equal([Attention.Loud, Attention.Silent, Attention.Loud], new[] { 0.0, 0.5, 1.0 }.Select(Ask));

    [Fact]
    public void Ask_AboveTheHourlyNumber_IsNothingUntilOneIsAnHourOld()
    {
        Assert.Equal([Attention.Loud, Attention.Loud, Attention.Loud], new[] { 0.0, 10, 20 }.Select(Ask));
        Assert.Equal([Attention.None, Attention.None], new[] { 30.0, 59 }.Select(Ask));
        Assert.Equal([Attention.Loud, Attention.None, Attention.Loud], new[] { 60.0, 65, 70 }.Select(Ask));
    }

    [Fact]
    public void StartOver_AllowsALoudOne_ButTheHourStillCounts()
    {
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(Attention.Loud, Ask(0.1 * i));
            _budget.StartOver();
        }

        Assert.Equal(Attention.None, Ask(0.3));
    }

    private Attention Ask(double minute) => _budget.Ask(s_start + TimeSpan.FromMinutes(minute));
}
