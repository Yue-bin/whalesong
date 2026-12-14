using System;
using System.IO;
using System.Threading.Tasks;
using WhaleSong.Security;
using WhaleSong.ViewModels;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>
/// 设置窗口的行为。这几条直接决定「填了 Key 到底有没有生效」，
/// 而它是最容易出「看起来保存了、其实没写进去」的地方。
/// </summary>
public sealed class SettingsViewModelTests : IDisposable
{
    private readonly string _dir;
    private readonly string _keyPath;
    private readonly string _keyFallbackPath;

    public SettingsViewModelTests()
    {
        _dir = TestPaths.CreateTempDirectory("settings");
        _keyPath = Path.Combine(_dir, "apikey.bin");
        _keyFallbackPath = Path.Combine(_dir, "apikey-fallback.bin");
    }

    public void Dispose() => TestPaths.TryDelete(_dir);

    private ApiKeyStore NewStore() => new(_keyPath, _keyFallbackPath);

    [Fact]
    public void Save_WritesApiKeyToEncryptedStore()
    {
        var store = NewStore();
        var settings = new AppSettings();
        var vm = new SettingsViewModel(settings, store, () => { })
        {
            ApiKeyInput = "sk-from-settings-window",
        };

        vm.SaveCommand.Execute(null);

        Assert.True(store.HasKey);
        Assert.Equal("sk-from-settings-window", NewStore().Load());
    }

    /// <summary>输入框留空表示「不改动已保存的 Key」，不能把已有的清掉。</summary>
    [Fact]
    public void Save_WithEmptyInput_KeepsExistingKey()
    {
        var store = NewStore();
        store.Save("sk-existing");

        var vm = new SettingsViewModel(new AppSettings(), store, () => { })
        {
            ApiKeyInput = "   ",
        };

        vm.SaveCommand.Execute(null);

        Assert.Equal("sk-existing", NewStore().Load());
    }

    [Theory]
    [InlineData(0, true)]   // 折扣价
    [InlineData(1, false)]  // 刊例价
    public void Save_MapsPriceBasisIndexToSettings(int index, bool expectDiscounted)
    {
        var settings = new AppSettings();
        var vm = new SettingsViewModel(settings, NewStore(), () => { })
        {
            PriceBasisIndex = index,
        };

        vm.SaveCommand.Execute(null);

        Assert.Equal(expectDiscounted, settings.UseDiscountedPrice);
        Assert.Equal(
            expectDiscounted ? 1.5m : 3.0m,
            settings.YuanPerTenThousandChars);
    }

    [Fact]
    public void Save_PersistsSelectedVoiceAsDefault()
    {
        var settings = new AppSettings();
        var vm = new SettingsViewModel(settings, NewStore(), () => { })
        {
            SelectedVoice = MainWindowViewModel.AvailableVoices[1], // tide
        };

        vm.SaveCommand.Execute(null);

        Assert.Equal("tide", settings.DefaultVoiceId);
    }

    [Fact]
    public void Save_NotifiesAppliedCallback()
    {
        var applied = 0;
        var vm = new SettingsViewModel(new AppSettings(), NewStore(), () => applied++)
        {
            ApiKeyInput = "sk-notify",
        };

        vm.SaveCommand.Execute(null);

        Assert.Equal(1, applied);
    }

    [Fact]
    public void ClearKey_RemovesStoredKey()
    {
        var store = NewStore();
        store.Save("sk-to-clear");

        var vm = new SettingsViewModel(new AppSettings(), store, () => { });
        vm.ClearKeyCommand.Execute(null);

        Assert.False(NewStore().HasKey);
    }

    /// <summary>保存失败要变成可读的状态文字，而不是让窗口崩掉或静默。</summary>
    [Fact]
    public void Save_WhenStoreFails_ReportsReadableStatus()
    {
        // 用文件占住目录路径，制造不可写
        var blocker = Path.Combine(_dir, "blocked");
        File.WriteAllText(blocker, "x");

        var store = new ApiKeyStore(
            Path.Combine(blocker, "apikey.bin"),
            Path.Combine(blocker, "apikey-fallback.bin"));

        var vm = new SettingsViewModel(new AppSettings(), store, () => { })
        {
            ApiKeyInput = "sk-doomed",
        };

        vm.SaveCommand.Execute(null);

        Assert.Contains("保存失败", vm.StatusText, StringComparison.Ordinal);
        Assert.Contains("无法保存", vm.StatusText, StringComparison.Ordinal);
    }

    /// <summary>
    /// 试听走的是真实播报链路，失败必须体现在状态文字上。
    /// 这里注入一个返回 false 的委托，模拟「音频设备未就绪」。
    /// </summary>
    [Fact]
    public async Task TestSpeak_WhenCallbackReportsFailure_ShowsMessage()
    {
        var vm = new SettingsViewModel(new AppSettings(), NewStore(), () => { }, () => Task.FromResult(false));

        await vm.TestSpeakCommand.ExecuteAsync(null);

        Assert.Contains("试听", vm.StatusText, StringComparison.Ordinal);
    }
}
