// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Controls.Localization;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.Pages.Shared;
using PageTexts = Nalix.Dashboard.Pages.Resources.Language;

namespace Nalix.Dashboard.Pages.Tests;

/// <summary>
/// The sentences about lasting load and the user's limits, read with real values.
/// </summary>
public sealed class NoticeTextTests
{
    [Theory]
    [InlineData(NoticeCode.StaysHigh, "95.0% on average for 1m 18s, usually 5.0%", "Trung bình 95.0% suốt 1m 18s, bình thường 5.0%")]
    [InlineData(NoticeCode.AlwaysHigh, "95.0% on average for 1m 18s", "Trung bình 95.0% suốt 1m 18s")]
    [InlineData(NoticeCode.AboveLimit, "95.0%, above the limit of 80.0% for the last 1m 18s", "95.0%, vượt ngưỡng 80.0% suốt 1m 18s qua")]
    [InlineData(NoticeCode.BelowLimit, "95.0%, below the limit of 80.0% for the last 1m 18s", "95.0%, dưới ngưỡng 80.0% suốt 1m 18s qua")]
    [InlineData(NoticeCode.WasAboveLimit, "Was above the limit of 80.0% for 1m 18s, up to 95.0%", "Đã vượt ngưỡng 80.0% trong 1m 18s, cao nhất 95.0%")]
    [InlineData(NoticeCode.WasBelowLimit, "Was below the limit of 80.0% for 1m 18s, down to 95.0%", "Đã xuống dưới ngưỡng 80.0% trong 1m 18s, thấp nhất 95.0%")]
    [InlineData(NoticeCode.AboveLimitOnAndOff, "Up to 95.0% in the last 1m 18s, above the limit of 80.0% on and off", "Cao nhất 95.0% trong 1m 18s qua, lúc vượt lúc không vượt ngưỡng 80.0%")]
    [InlineData(NoticeCode.BelowLimitOnAndOff, "Down to 95.0% in the last 1m 18s, below the limit of 80.0% on and off", "Thấp nhất 95.0% trong 1m 18s qua, lúc dưới lúc không dưới ngưỡng 80.0%")]
    [InlineData(NoticeCode.WasAboveLimitOnAndOff, "Was above the limit of 80.0% on and off for 1m 18s, up to 95.0%", "Đã vượt ngưỡng 80.0% từng lúc trong 1m 18s, cao nhất 95.0%")]
    [InlineData(NoticeCode.WasBelowLimitOnAndOff, "Was below the limit of 80.0% on and off for 1m 18s, down to 95.0%", "Đã xuống dưới ngưỡng 80.0% từng lúc trong 1m 18s, thấp nhất 95.0%")]
    public void EverySentence_ReadsInBothLanguages(NoticeCode code, string english, string vietnamese)
    {
        Quantity value = new(MetricPaths.CpuPercent, 95);
        Quantity duration = new("DurationMs", 78_000);
        Notice notice = code switch
        {
            NoticeCode.StaysHigh => new Notice(code, value, duration, new Quantity(MetricPaths.CpuPercent, 5)),
            NoticeCode.AlwaysHigh => new Notice(code, value, duration),
            _ => new Notice(code, value, new Quantity(MetricPaths.CpuPercent, 80), duration)
        };

        UiLanguage language = new();
        ResxStringLocalizer<PageTexts> texts = new(language);
        Assert.Equal(english, texts.Text(notice));
        _ = language.Set("vi");
        Assert.Equal(vietnamese, texts.Text(notice));
    }
}
