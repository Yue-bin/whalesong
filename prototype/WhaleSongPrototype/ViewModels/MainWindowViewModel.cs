using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhaleSongPrototype.Audio;
using WhaleSongPrototype.Tts;

namespace WhaleSongPrototype.ViewModels;

/// <summary>
/// 原型的主 ViewModel。
///
/// 已确定的交互规则（用户拍板）：
///   · Enter 即播放；**在飞请求只能有一个** —— 再按 Enter 就丢掉上一条、换成新的
///   · 「打断」只能清空本地播放缓冲，远端计费已经发生、不退（API 不支持中断后续传）
///   · 超过 10,000 计费字符直接拒绝，不做自动分段
///   · 音色可选，且**每条消息各自记录**用的是什么音色
/// </summary>
public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private const double CollapsedHeight = 92;
    private const double ExpandedHeight = 452;

    private readonly IAudioOutput _audio;
    private readonly DispatcherTimer _pollTimer;

    private int _sessionBillingChars;
    private decimal _sessionCost;
    private bool _disposed;

    [ObservableProperty]
    private string _input = string.Empty;

    [ObservableProperty]
    private TtsVoice _selectedVoice;

    [ObservableProperty]
    private bool _isSpeaking;

    [ObservableProperty]
    private bool _isSessionAlive;

    [ObservableProperty]
    private bool _isHistoryOpen;

    [ObservableProperty]
    private double _windowHeight = CollapsedHeight;

    [ObservableProperty]
    private string _historyToggleGlyph = "▾";

    [ObservableProperty]
    private string _statusText;

    [ObservableProperty]
    private string _errorText = string.Empty;

    [ObservableProperty]
    private string _billingText = string.Empty;

    [ObservableProperty]
    private string _sessionSummary = string.Empty;

    public MainWindowViewModel(IAudioOutput audio)
    {
        _audio = audio;

        Voices =
        [
            new TtsVoice("stella", "海星 · 女声"),
            new TtsVoice("tide", "暗潮 · 男声"),
        ];
        _selectedVoice = Voices[0];

        _statusText = "音频启动中…";

        RefreshBilling();
        RefreshSessionSummary();

        // 用一个轮询把「还在说」和「会话还活着」暴露出去 ——
        // 原型阶段够用，正式版应该改成播放器回调。
        _pollTimer = new DispatcherTimer(
            TimeSpan.FromMilliseconds(120),
            DispatcherPriority.Normal,
            (_, _) => Poll());
        _pollTimer.Start();
    }

    public IReadOnlyList<TtsVoice> Voices { get; }

    public ObservableCollection<HistoryEntry> History { get; } = [];

    partial void OnInputChanged(string value) => RefreshBilling();

    /// <summary>
    /// 打开音频设备。由 App 在窗口显示后调用，不会阻塞 UI。
    /// 失败时把原因摆到状态条上，而不是让整个程序崩掉——
    /// 原型阶段「能看见界面」比「能出声」更重要。
    /// </summary>
    public async Task StartAudioAsync()
    {
        try
        {
            await _audio.StartAsync().ConfigureAwait(true);
            StatusText = $"音频会话已开 · {_audio.DeviceName}";
            StartupLog.Write($"音频就绪，设备=[{_audio.DeviceName}]");
        }
        catch (Exception ex)
        {
            StatusText = "音频未就绪";
            ErrorText = $"音频启动失败：{ex.Message}";
            StartupLog.Write("[FATAL] 音频启动失败", ex);
        }
    }

    [RelayCommand]
    private void Send()
    {
        var text = Input.Trim();
        if (text.Length == 0) return;

        var billingChars = BillingEstimator.CountBillingChars(text);

        if (billingChars > BillingEstimator.MaxBillingCharsPerRequest)
        {
            var maxHan = BillingEstimator.MaxBillingCharsPerRequest / 2;
            ErrorText = $"太长：{billingChars:N0} 计费字符，上限 {BillingEstimator.MaxBillingCharsPerRequest:N0}（约合 {maxHan:N0} 汉字）";
            return;
        }

        if (!_audio.IsSessionAlive)
        {
            ErrorText = "音频设备还没就绪，稍等一下再按 Enter";
            return;
        }

        ErrorText = string.Empty;

        // 「在飞只能有一个」：先把上一条还没播完的丢掉
        _audio.StopAndClear();

        var pcm = ToneSynth.SynthesizeMotif(_audio.SampleRate, billingChars);
        _audio.Enqueue(pcm);

        var cost = BillingEstimator.EstimateYuan(
            billingChars,
            BillingEstimator.DiscountedYuanPerTenThousandChars);

        _sessionBillingChars += billingChars;
        _sessionCost += cost;

        History.Insert(0, new HistoryEntry(
            DateTime.Now.ToString("HH:mm:ss"),
            TrimForDisplay(text),
            SelectedVoice.DisplayName,
            billingChars,
            cost));

        RefreshSessionSummary();
        IsSpeaking = true;
    }

    [RelayCommand]
    private void Stop()
    {
        _audio.StopAndClear();
        IsSpeaking = false;
    }

    [RelayCommand]
    private void ToggleHistory()
    {
        IsHistoryOpen = !IsHistoryOpen;
        WindowHeight = IsHistoryOpen ? ExpandedHeight : CollapsedHeight;
        HistoryToggleGlyph = IsHistoryOpen ? "▴" : "▾";
    }

    private void Poll()
    {
        IsSpeaking = _audio.BufferedDuration > TimeSpan.FromMilliseconds(30);
        IsSessionAlive = _audio.IsSessionAlive;
    }

    private void RefreshBilling()
    {
        var chars = BillingEstimator.CountBillingChars(Input);
        var cost = BillingEstimator.EstimateYuan(chars, BillingEstimator.DiscountedYuanPerTenThousandChars);
        BillingText = $"{chars:N0} 字 · ≈¥{cost:F4}";
    }

    private void RefreshSessionSummary()
        => SessionSummary = $"本次 ¥{_sessionCost:F4} · {_sessionBillingChars:N0} 字";

    private static string TrimForDisplay(string text)
        => text.Length <= 120 ? text : text[..120] + "…";

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _pollTimer.Stop();
        _audio.Dispose();
    }
}
