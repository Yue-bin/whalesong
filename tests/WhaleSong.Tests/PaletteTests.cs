using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using WhaleSong.Tests.Ui;
using WhaleSong.Views;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>
/// 深色调色板（Themes/DarkPalette.axaml）的守门测试：
///   · 三个窗口的 XAML 里不许再写颜色字面量，一律走 {DynamicResource xxxBrush}
///   · 引用的键必须在调色板里存在，调色板里的每个键也都得有人用（不留死色）
///   · 运行时窗口确实解析到了调色板里的颜色（DynamicResource 找不到键是静默失败，
///     只看编译通过抓不住，这里实际起窗口检查一次）
/// </summary>
public sealed class PaletteTests
{
    private static readonly Regex RawColorLiteral = new(@"=""#[0-9A-Fa-f]{6,8}""", RegexOptions.Compiled);
    private static readonly Regex DynamicResourceRef = new(@"\{DynamicResource\s+([A-Za-z0-9_]+)\s*\}", RegexOptions.Compiled);
    private static readonly Regex PaletteKey = new(@"x:Key=""([A-Za-z0-9_]+)""", RegexOptions.Compiled);

    private static string RepoRoot => UiTestContext.RepoRoot;

    private static string[] ViewFiles =>
        Directory.GetFiles(Path.Combine(RepoRoot, "src", "WhaleSong", "Views"), "*.axaml");

    private static string PalettePath =>
        Path.Combine(RepoRoot, "src", "WhaleSong", "Themes", "DarkPalette.axaml");

    private static HashSet<string> ReadPaletteKeys()
        => PaletteKey.Matches(File.ReadAllText(PalettePath))
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

    [Fact]
    public void Views_DoNotHardCodeColors()
    {
        var offenders = new List<string>();
        foreach (var file in ViewFiles)
        {
            var text = File.ReadAllText(file);
            foreach (Match m in RawColorLiteral.Matches(text))
            {
                offenders.Add($"{Path.GetFileName(file)}: {m.Value}");
            }
        }

        Assert.True(offenders.Count == 0,
            "视图里又出现了硬编码颜色，应改用 Themes/DarkPalette.axaml 里的资源：\n" + string.Join("\n", offenders));
    }

    [Fact]
    public void DynamicResourceReferences_ExistInPalette_AndEveryPaletteKeyIsUsed()
    {
        var paletteKeys = ReadPaletteKeys();
        Assert.NotEmpty(paletteKeys);

        var referenced = new HashSet<string>(StringComparer.Ordinal);
        var missing = new List<string>();

        foreach (var file in ViewFiles)
        {
            var text = File.ReadAllText(file);
            foreach (Match m in DynamicResourceRef.Matches(text))
            {
                var key = m.Groups[1].Value;
                referenced.Add(key);
                if (!paletteKeys.Contains(key))
                {
                    missing.Add($"{Path.GetFileName(file)}: {key}");
                }
            }
        }

        Assert.True(missing.Count == 0,
            "视图引用了调色板里不存在的资源（运行时会静默解析失败）：\n" + string.Join("\n", missing));

        var unused = paletteKeys.Where(k => !referenced.Contains(k)).OrderBy(k => k).ToList();
        Assert.True(unused.Count == 0,
            "调色板里有没被任何视图引用的颜色：\n" + string.Join("\n", unused));
    }

    [AvaloniaFact]
    public void MainWindow_ResolvesPaletteBrushAtRuntime()
    {
        using var ctx = new UiTestContext();
        var window = new MainWindow { DataContext = ctx.ViewModel };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var history = window.FindControl<Border>("HistoryPanel");
        Assert.NotNull(history);
        var brush = Assert.IsType<SolidColorBrush>(history!.Background);
        Assert.Equal(Color.Parse("#0AFFFFFF"), brush.Color);

        var onboarding = window.FindControl<Border>("OnboardingPanel");
        Assert.NotNull(onboarding);
        Assert.Equal(Color.Parse("#406EA8FE"), Assert.IsType<SolidColorBrush>(onboarding!.BorderBrush).Color);

        window.Close();
    }

    [AvaloniaFact]
    public void SettingsAndConfirmWindows_ResolveWindowBackgroundFromPalette()
    {
        using var ctx = new UiTestContext();
        var settings = new SettingsWindow { DataContext = ctx.ViewModel.CreateSettingsViewModel() };
        Assert.Equal(Color.Parse("#FF17181B"), Assert.IsType<SolidColorBrush>(settings.Background).Color);

        var confirm = new ConfirmSpeakWindow();
        Assert.Equal(Color.Parse("#FF17181B"), Assert.IsType<SolidColorBrush>(confirm.Background).Color);
    }
}
