using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhaleSong.Persistence;
using WhaleSong.Security;

namespace WhaleSong.ViewModels;

/// <summary>
/// 设置窗口的 ViewModel。
///
/// 三项设置各有各的「生效路径」：
///   · API Key —— 存进 DPAPI 文件后，<c>FallbackTtsClient</c> 下次请求就会用上，无需重启
///   · 计价口径 —— 主窗口读的是同一个 <see cref="AppSettings"/> 实例，改完立刻影响显示
///   · 默认音色 —— 直接改主窗口当前选中的音色
/// </summary>
public partial class SettingsViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly ApiKeyStore _keyStore;
    private readonly Action _onApplied;

    [ObservableProperty]
    public partial string ApiKeyInput { get; set; } = string.Empty;

    /// <summary>0 = 折扣价，1 = 刊例价。用索引而不是两个 RadioButton，绑定更直接。</summary>
    [ObservableProperty]
    public partial int PriceBasisIndex { get; set; }

    [ObservableProperty]
    public partial TtsVoice SelectedVoice { get; set; }

    [ObservableProperty]
    public partial string StatusText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasStoredKey { get; set; }

    public SettingsViewModel(AppSettings settings, ApiKeyStore keyStore, Action onApplied)
    {
        _settings = settings;
        _keyStore = keyStore;
        _onApplied = onApplied;

        Voices = MainWindowViewModel.AvailableVoices;

        PriceBasisIndex = _settings.UseDiscountedPrice ? 0 : 1;
        SelectedVoice = Voices.FirstOrDefault(v => v.Id == _settings.DefaultVoiceId) ?? Voices[0];
        HasStoredKey = _keyStore.HasKey;

        StatusText = HasStoredKey
            ? "已配置 API Key（重新输入可覆盖）"
            : "尚未配置 API Key，当前只能播放本地占位音";
    }

    public IReadOnlyList<TtsVoice> Voices { get; }

    [RelayCommand]
    private void Save()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(ApiKeyInput))
            {
                _keyStore.Save(ApiKeyInput.Trim());
                ApiKeyInput = string.Empty;
                HasStoredKey = true;
            }

            _settings.UseDiscountedPrice = PriceBasisIndex == 0;
            _settings.DefaultVoiceId = SelectedVoice.Id;

            _onApplied();

            StatusText = HasStoredKey
                ? "已保存。新 Key 立即生效，不需要重启。"
                : "已保存（仍未配置 API Key）";
        }
        catch (Exception ex)
        {
            StatusText = $"保存失败：{ex.Message}";
        }
    }

    [RelayCommand]
    private void ClearKey()
    {
        try
        {
            _keyStore.Clear();
            HasStoredKey = false;
            StatusText = "API Key 已删除。现在会退回本地占位音。";
            _onApplied();
        }
        catch (Exception ex)
        {
            StatusText = $"删除失败：{ex.Message}";
        }
    }
}
