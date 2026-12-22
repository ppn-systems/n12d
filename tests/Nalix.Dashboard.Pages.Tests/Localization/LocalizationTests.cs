// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text.Json;
using System.Text.RegularExpressions;
using Nalix.Dashboard.Application.Logging;
using Nalix.Dashboard.Controls.Localization;
using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Dashboard.Pages.Layout;
using Nalix.Dashboard.Pages.Shared;
using ControlTexts = Nalix.Dashboard.Controls.Resources.Language;
using PageTexts = Nalix.Dashboard.Pages.Resources.Language;

namespace Nalix.Dashboard.Pages.Tests.Localization;

/// <summary>
/// Guards the resx files: a text that is missing in one language, or everywhere, fails here and not on screen.
/// </summary>
public sealed partial class LocalizationTests
{
    [Fact]
    public void EveryLanguage_HasTheSameTextsAndPlaceholders()
    {
        foreach (Type marker in new[] { typeof(PageTexts), typeof(ControlTexts) })
        {
            IReadOnlyDictionary<string, string> english = Read(marker, null);
            Assert.True(english.Count > 0, marker.FullName + " is embedded");
            foreach ((string code, _) in UiLanguage.Supported.Where(static l => l.Key != UiLanguage.Default))
            {
                IReadOnlyDictionary<string, string> other = Read(marker, code);
                Assert.Equal(string.Empty, string.Join(", ", english.Keys.Except(other.Keys).Concat(other.Keys.Except(english.Keys))));
                foreach ((string key, string text) in english)
                {
                    Assert.Equal(key + Placeholders(text), key + Placeholders(other[key]));
                }
            }
        }
    }

    [Fact]
    public void EveryKeyBuiltFromAName_Exists()
    {
        IReadOnlyDictionary<string, string> texts = Read(typeof(PageTexts), null);
        IEnumerable<string> keys =
        [
            .. Enum.GetNames<NoticeCode>().Select(static n => "Notice_" + n),
            .. Enum.GetNames<FindingSeverity>().Select(static n => "Severity_" + n),
            .. Enum.GetNames<LogLevel>().Select(static n => "Level_" + n),
            .. Sections.All.SelectMany(static s => new[] { "Section_" + s.Key, $"Section_{s.Key}_Hint" }),
            .. Sections.All.SelectMany(static s => SectionHighlights.For(s.Key)).Select(static p => "Lane_" + p),
            .. Sections.All.SelectMany(static s => SectionHighlights.For(s.Key)).Where(Counters.Contains).SelectMany(Whole),
            .. NavModel.Areas.SelectMany(static a => a.Pages.Select(static p => p.LabelKey).Append(a.LabelKey)),
        ];
        Assert.Equal(string.Empty, string.Join(", ", keys.Where(k => !texts.ContainsKey(k))));
    }

    [Fact]
    public void EveryWatchedMetric_HasANameOfItsOwn()
    {
        foreach (string? code in new[] { null, "vi" })
        {
            IReadOnlyDictionary<string, string> texts = Read(typeof(PageTexts), code);
            string[] names = [.. DiagnosticsAnalyzer.Metrics.Select(m => texts.GetValueOrDefault("Metric_" + m) ?? texts.GetValueOrDefault("Lane_" + m) ?? "missing " + m)];
            Assert.DoesNotContain(names, static n => n.StartsWith("missing", StringComparison.Ordinal));
            Assert.Equal(names.Length, names.Distinct().Count());
        }
    }

    [Fact]
    public void EveryKeyWrittenInTheSources_Exists()
    {
        foreach ((string folder, Type marker) in new[] { ("Nalix.Dashboard.Pages", typeof(PageTexts)), ("Nalix.Dashboard.Controls", typeof(ControlTexts)) })
        {
            IReadOnlyDictionary<string, string> texts = Read(marker, null);
            string[] missing = [.. Directory.EnumerateFiles(Path.Combine(Root(), "src", folder), "*.razor", SearchOption.AllDirectories)
                .SelectMany(static file => KeyInSource().Matches(File.ReadAllText(file)).Select(static m => m.Groups[1].Value))
                .Where(key => !texts.ContainsKey(key))];
            Assert.Equal(string.Empty, string.Join(", ", missing));
        }
    }

    [Fact]
    public void Localizer_FollowsTheLanguage()
    {
        UiLanguage language = new();
        ResxStringLocalizer<PageTexts> texts = new(language);
        FieldNames fields = new(language);
        Notice failure = new(NoticeCode.ConnectFailed, "wss://a", new Notice(NoticeCode.KeyRejected));

        Assert.Equal("Connecting to wss://a failed: The access key was rejected.", texts.Text(failure));
        Assert.Equal("Total bytes sent", fields.Of("TotalBytesSent"));
        Assert.True(texts.Text(new Notice(NoticeCode.Rising, new Quantity("Process.FragmentedBytes", 1048576), "2")).StartsWith("Rising by 1.0 MiB/min", StringComparison.Ordinal), "a quantity carries its unit");
        Assert.True(language.Set("vi"), "changed");
        Assert.Equal("Kết nối tới wss://a thất bại: Khoá truy cập bị từ chối.", texts.Text(failure));
        Assert.Equal("Đã gửi", fields.Of("TotalBytesSent"));
        Assert.Equal("Brand new field", fields.Of("BrandNewField"));
        Assert.True(texts["nope"].ResourceNotFound, "an unknown key says so");
        Assert.True(language.Set("xx"), "an unknown language is English");
        Assert.Equal("Connect", texts["Connect"].Value);
    }

    [Fact]
    public void Manifest_PointsAtFilesThatExist()
    {
        string root = Path.Combine(Root(), "src", "Nalix.Dashboard", "wwwroot");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "manifest.json")));
        foreach (string list in new[] { "icons", "screenshots" })
        {
            foreach (JsonElement image in manifest.RootElement.GetProperty(list).EnumerateArray())
            {
                string src = image.GetProperty("src").GetString()!;
                Assert.True(File.Exists(Path.Combine(root, src)), src + " exists");
                if (src.EndsWith(".png", StringComparison.Ordinal))
                {
                    byte[] png = File.ReadAllBytes(Path.Combine(root, src));
                    int width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16));
                    int height = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20));
                    Assert.Equal($"{src} {width}x{height}", $"{src} {image.GetProperty("sizes").GetString()}");
                }
            }
        }

        foreach (JsonElement shortcut in manifest.RootElement.GetProperty("shortcuts").EnumerateArray())
        {
            Assert.NotNull(NavModel.Resolve(shortcut.GetProperty("url").GetString()!.TrimStart('/')));
        }
    }

    // The share beside a lane is named by what it is a share of.
    private static IEnumerable<string> Whole(string path)
    {
        int field = path.Length - MetricPaths.FieldOf(path).Length;
        string[] wholes = ["TotalConsumesAttempted", "TotalStoresAttempted", "TotalAttempts", "TotalExecutions", "TotalMessages", "DatagramsReceived", "TotalInvoked", "TotalGetOperations"];
        foreach (string whole in wholes)
        {
            ReportNode section = ReportNode.CreateObject(path[..(field - 1)], [ReportNode.CreateNumber(path[field..], 50), ReportNode.CreateNumber(whole, 100)]);
            MetricHistory history = new(2);
            history.Record(new ObservationSnapshot(1, default, ReportNode.CreateObject(string.Empty, [section]), 0, 0));
            if (whole != path[field..] && Remarkable.Share(history, path, out string named) > 0)
            {
                yield return "ShareOf_" + named;
            }
        }
    }

    [GeneratedRegex("""\bL\["([^"]+)"(?! \+)""")]
    private static partial Regex KeyInSource();

    [GeneratedRegex("""\{\d\}""")]
    private static partial Regex Placeholder();

    private static string Placeholders(string text) => string.Join(' ', Placeholder().Matches(text).Select(static m => m.Value).Distinct().Order(StringComparer.Ordinal));

    private static IReadOnlyDictionary<string, string> Read(Type marker, string? code)
        => ResxTexts.Read(marker.Assembly, marker.FullName + (code is null ? null : "." + code));

    private static string Root()
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "Directory.Packages.props")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        return folder ?? throw new InvalidOperationException("Run the tests from a checkout.");
    }
}
