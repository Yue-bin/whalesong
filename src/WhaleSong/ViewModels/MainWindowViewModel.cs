using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhaleSong.Audio;
using WhaleSong.Cache;
using WhaleSong.Diagnostics;
using WhaleSong.Speech;
using WhaleSong.Tts;

namespace WhaleSong.ViewModels;

/// <summary>
/// 主窗口 ViewModel。只做呈现：编排逻辑在 <see cref="SpeechPipeline"/>，缓存与淘汰在 <see cref="AudioCache"/>。
///
/// 已确定的交互规则（需求方拍板）：
///   · Enter 即播放；<b>在飞请求只能有一个</b> —— 再按 Enter 就取消上一条、换成新的
///   · 「打断」只能清空本地播放缓冲；服务端不支持中断后续传，已计费的不退
///   · 超过 10,000 计费字符直接拒绝，不自动分段
///   · 音色每条各自可选；缓存与计费都带音色维度
///   · 费用按折扣价展示（可切刊例价），并显示单次 / 会话累计 / **缓存省下** 三项
/// </summary>
public partial class MainWindowViewModel : ViewModelBase, IDisposable
{
    private const double CollapsedHeight = 92;
    private const double ExpandedHeight = 452;

    private readonly IAudioOutput _audio;
    private readonly ITtsClient _tts;
    private readonly AudioCache _cache;
    private readonly SpeechPipeline _pipeline;
    private readonly DispatcherTimer _pollTimer;

    private CancellationTokenSource? _inFlight;
    private int _sessionBillingChars;
    private decimal _sessionCost;
    private decimal _sessionCostSaved;
    private bool _disposed;

    [ObservableProperty]
    public partial string Input { get; set; } = string.Empty;

    [ObservableProperty]
    public partial TtsVoice SelectedVoice { get; set; }

    [ObservableProperty]
    public partial bool IsSpeaking { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool IsSessionAlive { get; set; }

    [ObservableProperty]
    public partial bool IsHistoryOpen { get; set; }

    [ObservableProperty]
    public partial double WindowHeight { get; set; } = CollapsedHeight;

    [ObservableProperty]
    public partial string StatusText { get; set; }

    [ObservableProperty]
    public partial string ErrorText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BillingText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SessionSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CacheSummary { get; set; } = string.Empty;

    public MainWindowViewModel(IAudioOutput audio, ITtsClient tts, AudioCache cache)
    {
        _audio = audio;
        _tts = tts;
        _cache = cache;

        // 价格口径可能被设置界面改，所以用委托而不是取值快照
        _pipeline = new SpeechPipeline(tts, audio, cache, () => YuanPerTenThousandChars);

        Voices =
        [
            new TtsVoice("stella", "海星 · 女声"),
            new TtsVoice("tide", "暗潮 · 男声"),
        ];

        SelectedVoice = Voices[0];
        StatusText = "音频启动中…";

        RefreshBilling();
        RefreshSessionSummary();
        RefreshCacheSummary();

        // 轮询把「还在说」和「会话还活着」暴露给 UI。
        // 正式版应改成播放器的 PlaybackStopped 回调 + 音频会话事件。
        _pollTimer = new DispatcherTimer(
            TimeSpan.FromMilliseconds(120),
            DispatcherPriority.Normal,
            (_, _) => Poll());
        _pollTimer.Start();
    }

    public IReadOnlyList<TtsVoice> Voices { get; }

    public ObservableCollection<HistoryEntry> History { get; } = [];

    /// <summary>计价口径。默认折扣价 1.5 元；设置里可切刊例价 3.0。</summary>
    public decimal YuanPerTenThousandChars { get; set; } = BillingEstimator.DiscountedYuanPerTenThousandChars;

    partial void OnInputChanged(string value) => RefreshBilling();

    /// <summary>
    /// 打开音频设备。由 App 在窗口显示后调用，不阻塞 UI。
    /// 失败时把原因摆到状态条，而不是让整个程序崩掉。
    /// </summary>
    public async Task StartAudioAsync()
    {
        try
        {
            await _audio.StartAsync().ConfigureAwait(true);
            // 把合成器名字也带上：用户要能一眼看出现在听到的是真 TTS 还是占位音
            StatusText = $"音频会话已开 · {_audio.DeviceName} · {_tts.DisplayName}";
            StartupLog.Write($"音频就绪，设备=[{_audio.DeviceName}] 合成器=[{_tts.DisplayName}]");
        }
        catch (Exception ex)
        {
            StatusText = "音频未就绪";
            ErrorText = $"音频启动失败：{ex.Message}";
            StartupLog.Write("[FATAL] 音频启动失败", ex);
        }
    }

    [RelayCommand]
    private async Task SendAsync()
    {
        var text = Input.Trim();
        if (text.Length == 0) return;

        var billingChars = BillingEstimator.CountBillingChars(text);

        if (billingChars > BillingEstimator.MaxBillingCharsPerRequest)
        {
            var maxHan = BillingEstimator.MaxBillingCharsPerRequest / 2;
            ErrorText = $"太长：{billingChars:N0} 计费字符，上限 {BillingEstimator.MaxBillingCharsPerRequest:N0}"
                      + $"（约合 {maxHan:N0} 汉字）";
            return;
        }

        if (!_audio.IsSessionAlive)
        {
            ErrorText = "音频设备还没就绪，稍等一下再按 Enter";
            return;
        }

        // 「在飞只能有一个」：先取消上一条
        _inFlight?.Cancel();
        var cts = new CancellationTokenSource();
        _inFlight = cts;

        ErrorText = string.Empty;
        _audio.StopAndClear(); // 打断正在播的
        IsBusy = true;

        try
        {
            var outcome = await _pipeline
                .SpeakAsync(text, SelectedVoice.Id, billingChars, cts.Token)
                .ConfigureAwait(true);

            _sessionBillingChars += billingChars;
            if (outcome.CacheHit) _sessionCostSaved += EstimateCost(billingChars);
            else _sessionCost += outcome.CostYuan;

            History.Insert(0, new HistoryEntry(
                DateTime.Now.ToString("HH:mm:ss"),
                TrimForDisplay(text),
                SelectedVoice.DisplayName,
                SelectedVoice.Id,
                billingChars,
                outcome.CostYuan,
                outcome.CacheHit,
                Cancelled: false));

            RefreshSessionSummary();
            RefreshCacheSummary();
            IsSpeaking = true;
        }
        catch (OperationCanceledException)
        {
            // 被新的请求顶掉了。请求大概率已经发出，服务端可能已计费，
            // 所以按估算计入累计 —— 对一个「费用估算」工具来说，少报支出比高估更糟。
            var cost = EstimateCost(billingChars);
            _sessionBillingChars += billingChars;
            _sessionCost += cost;

            History.Insert(0, new HistoryEntry(
                DateTime.Now.ToString("HH:mm:ss"),
                TrimForDisplay(text),
                SelectedVoice.DisplayName,
                SelectedVoice.Id,
                billingChars,
                cost,
                CacheHit: false,
                Cancelled: true));

            RefreshSessionSummary();
        }
        catch (Exception ex)
        {
            ErrorText = $"合成失败：{ex.Message}";
            StartupLog.Write("[warn] 合成失败", ex);
        }
        finally
        {
            if (ReferenceEquals(_inFlight, cts)) _inFlight = null;
            IsBusy = false;
            cts.Dispose();
        }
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
        RefreshCacheSummary();
    }

    private void Poll()
    {
        IsSpeaking = _audio.BufferedDuration > TimeSpan.FromMilliseconds(30);
        IsSessionAlive = _audio.IsSessionAlive;
    }

    private decimal EstimateCost(int billingChars)
        => BillingEstimator.EstimateYuan(billingChars, YuanPerTenThousandChars);

    private void RefreshBilling()
    {
        var chars = BillingEstimator.CountBillingChars(Input);
        BillingText = $"{chars:N0} 字 · ≈¥{EstimateCost(chars):F4}";
    }

    private void RefreshSessionSummary()
        => SessionSummary = $"本次 ¥{_sessionCost:F4} · {_sessionBillingChars:N0} 字 · 省 ¥{_sessionCostSaved:F4}";

    private void RefreshCacheSummary()
    {
        if (!_cache.IsAvailable)
        {
            // 缓存不可用是「降级」不是「错误」：照样能说话，只是每次都花钱。
            // 这里必须说清楚，否则用户会以为缓存生效了却没命中。
            CacheSummary = "缓存不可用";
            return;
        }

        var count = _cache.Count;
        var usedMb = _cache.TotalBytes / 1024.0 / 1024.0;
        var maxMb = _cache.MaxBytes / 1024.0 / 1024.0;
        CacheSummary = $"缓存 {count} 条 · {usedMb:F1} / {maxMb:F0} MB";
    }

    private static string TrimForDisplay(string text)
        => text.Length <= 120 ? text : text[..120] + "…";

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _inFlight?.Cancel();
        _inFlight?.Dispose();
        _pollTimer.Stop();
        _audio.Dispose();
    }
}
