using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using WhaleSong.Tests.Ui;
using WhaleSong.Views;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>
/// 首启引导条（主窗内嵌）的行为：
///   · 没 Key 且没走过引导时出现
///   · 填 Key 保存 → 收起 + 持久化 + Key 生效
///   · 跳过 → 收起 + 持久化，不填 Key 也能继续用占位音
///   · 在设置窗里补了 Key，引导条也要收起
/// </summary>
public sealed class OnboardingTests
{
    [AvaloniaFact]
    public void FirstRunWithoutKey_ShowsBar()
    {
        using var ctx = new UiTestContext(firstRunCompleted: false);

        Assert.True(ctx.ViewModel.IsOnboardingVisible);
    }

    [AvaloniaFact]
    public void AlreadyCompleted_DoesNotShowBar()
    {
        using var ctx = new UiTestContext(firstRunCompleted: true);

        Assert.False(ctx.ViewModel.IsOnboardingVisible);
    }

    [AvaloniaFact]
    public async Task SaveKey_HidesBarAndPersists()
    {
        using var ctx = new UiTestContext(firstRunCompleted: false);
        var vm = ctx.ViewModel;
        await vm.StartAudioAsync();

        vm.OnboardingKeyInput = "  sk-onboard-test  ";
        vm.SaveOnboardingKeyCommand.Execute(null);

        Assert.False(vm.IsOnboardingVisible);
        Assert.Equal("sk-onboard-test", ctx.KeyStore.Load());
        Assert.Equal(string.Empty, vm.OnboardingKeyInput);
        Assert.True(ctx.StateStore.Load().HasCompletedFirstRun);
        Assert.DoesNotContain("未配置 API Key", vm.StatusText);
    }

    [AvaloniaFact]
    public void SaveKey_EmptyInput_StaysVisibleWithError()
    {
        using var ctx = new UiTestContext(firstRunCompleted: false);
        var vm = ctx.ViewModel;

        vm.OnboardingKeyInput = "   ";
        vm.SaveOnboardingKeyCommand.Execute(null);

        Assert.True(vm.IsOnboardingVisible);
        Assert.True(vm.HasOnboardingError);
        Assert.False(ctx.KeyStore.HasKey);
    }

    [AvaloniaFact]
    public void Skip_HidesBarAndPersists()
    {
        using var ctx = new UiTestContext(firstRunCompleted: false);
        var vm = ctx.ViewModel;

        vm.SkipOnboardingCommand.Execute(null);

        Assert.False(vm.IsOnboardingVisible);
        Assert.False(ctx.KeyStore.HasKey);
        Assert.True(ctx.StateStore.Load().HasCompletedFirstRun);
    }

    [AvaloniaFact]
    public void SavingKeyInSettings_AlsoHidesBar()
    {
        using var ctx = new UiTestContext(firstRunCompleted: false);
        var vm = ctx.ViewModel;
        var settings = vm.CreateSettingsViewModel();

        settings.ApiKeyInput = "sk-settings-test";
        settings.SaveCommand.Execute(null);

        Assert.False(vm.IsOnboardingVisible);
        Assert.Equal("sk-settings-test", ctx.KeyStore.Load());
    }

    [AvaloniaFact]
    public void OnboardingPanel_InWindow_IsVisibleAndCollapsesAfterSkip()
    {
        using var ctx = new UiTestContext(firstRunCompleted: false);
        var window = new MainWindow { DataContext = ctx.ViewModel };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var panel = window.FindControl<Border>("OnboardingPanel");
        Assert.NotNull(panel);
        Assert.True(panel!.IsVisible, "首启时引导条应该可见");

        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame!.Save(
            Path.Combine(UiTestContext.ArtifactDirectory, "main-onboarding.png"),
            PngBitmapEncoderOptions.Default);

        var heightWithBar = window.Bounds.Height;

        ctx.ViewModel.SkipOnboardingCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(panel.IsVisible);
        Assert.True(window.Bounds.Height < heightWithBar,
            $"跳过引导后窗口应自动缩回：{heightWithBar:F1} -> {window.Bounds.Height:F1}");

        window.Close();
    }
}
