using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhaleSong.Audio;
using WhaleSong.Cache;
using WhaleSong.Diagnostics;
using WhaleSong.Persistence;
using WhaleSong.Security;
using WhaleSong.Speech;
using WhaleSong.Tts;

namespace WhaleSong.ViewModels;

/// <summary>
/// 主窗口 ViewModel。只做呈现与汇总：
/// 编排在 <see cref="SpeechPipeline"/>，缓存在 <see cref="AudioCache"/>，
/// 持久化在 <see cref="StateStore"/>，排序规则在 <see cref="ListOrdering"/>。
///
/// 已确定的交互规则（需求方拍板）：
///   · Enter 即播放；<b>在飞请求只能有一个</b> —— 再按 Enter 就取消上一条、换成新的
///   · 「打断」只能清空本地播放缓冲；服务端不支持中断后续传，已计费的不退
///   · 超过 10,000 计费字符直接拒绝，不自动分段
///   · 音色每条各自可选；缓存与计费都带音色维度
///   · 费用按折扣价展示（可切刊例价），显示单次 / 会话累计 / 缓存省下三项
///   · 置顶：不分组、排最上方、按最近置顶时间倒序、按「文本+音色」、不参与淘汰
///   · 置顶的行缓存失效时，重放前必须弹一次预估费用确认
/// </summary>
public partial class MainWindowViewModel : ViewModelBase, IDisposable
{
    private const double CollapsedHeight = 108;
    private const double ExpandedHeight = 468;

    /// <summary>窗口宽度可拉伸的范围与默认值。下限取 640：再窄输入框就只剩几十像素，没法用。</summary>
    public const double MinWindowWidth = 640;
    public const double MaxWindowWidth = 1600;
    public const double DefaultWindowWidth = 820;

    private readonly IAudioOutput _audio;
    private readonly ITtsClient _tts;
    private readonly AudioCache _cache;
    private readonly StateStore _stateStore;
    private readonly IConfirmDialog _confirm;
    private readonly AppSettings _settings;
    private readonly ApiKeyStore _keyStore;
    private readonly SpeechPipeline _pipeline;
    private readonly DispatcherTimer _pollTimer;

    private readonly List<HistoryRecord> _history = [];
    private readonly AppState _state;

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

    /// <summary>窗口宽度。由右边缘的拉伸握把拖动改变，并跨重启保留。</summary>
    [ObservableProperty]
    public partial double WindowWidth { get; set; } = DefaultWindowWidth;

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

    /// <summary>常驻的引导/提醒文案。与 <see cref="ErrorText"/> 互斥显示。</summary>
    [ObservableProperty]
    public partial string HintText { get; set; } = string.Empty;

    /// <summary>错误优先：有错误时不显示提醒，避免两段文字挤在一行。</summary>
    public bool IsHintVisible => HintText.Length > 0 && ErrorText.Length == 0;

    partial void OnHintTextChanged(string value) => OnPropertyChanged(nameof(IsHintVisible));

    partial void OnErrorTextChanged(string value) => OnPropertyChanged(nameof(IsHintVisible));

    /// <summary>首次运行（既没配 Key、也没走过引导）时，由 View 层自动弹一次设置窗。</summary>
    public bool ShouldOpenSettingsOnStartup { get; private set; }

    /// <summary>
    /// 窗口是否**置顶**（始终在最上层）。默认置顶：它是开黑时用的悬浮条，被盖住就没意义了。
    /// 想看被它挡住的画面时可以临时取消置顶。
    ///
    /// 注意：这是「置顶」不是「锁定位置」—— 置顶与否都不影响拖动窗口。
    /// （之前按钮文案写「固定」，容易被理解成不能拖，已统一改成「置顶」。）
    /// </summary>
    [ObservableProperty]
    public partial bool IsWindowPinned { get; set; } = true;

    public bool IsWindowUnpinned => !IsWindowPinned;

    partial void OnIsWindowPinnedChanged(bool value) => OnPropertyChanged(nameof(IsWindowUnpinned));

    [RelayCommand]
    private void ToggleWindowPin() => IsWindowPinned = !IsWindowPinned;

    /// <summary>
    /// 点击穿透。开启后本窗口不再接收鼠标事件，可以直接操作它后面的窗口。
    ///
    /// ⚠️ 这是**单向门**：开启之后就无法在本窗口内关掉它，只能从托盘菜单切回来。
    /// 所以托盘是这个功能的前提，不能单独提供。
    /// </summary>
    [ObservableProperty]
    public partial bool IsClickThrough { get; set; }

    [RelayCommand]
    private void ToggleClickThrough() => IsClickThrough = !IsClickThrough;

    public MainWindowViewModel(
        IAudioOutput audio,
        ITtsClient tts,
        AudioCache cache,
        StateStore stateStore,
        IConfirmDialog confirm,
        AppSettings settings,
        ApiKeyStore keyStore)
    {
        _audio = audio;
        _tts = tts;
        _cache = cache;
        _stateStore = stateStore;
        _confirm = confirm;
        _settings = settings;
        _keyStore = keyStore;

        // 价格口径可能被设置界面改，所以用委托而不是取值快照
        _pipeline = new SpeechPipeline(tts, audio, cache, () => YuanPerTenThousandChars);

        Voices = AvailableVoices;

        _state = _stateStore.Load();
        _history.AddRange(_state.History);

        // 恢复上次拉伸出来的宽度；越界或未设置就回落到默认值
        WindowWidth = Math.Clamp(
            _state.WindowWidth <= 0 ? DefaultWindowWidth : _state.WindowWidth,
            MinWindowWidth, MaxWindowWidth);

        // 把落盘的设置灌回共享对象，让主窗口与设置窗口看到同一份
        _settings.UseDiscountedPrice = _state.UseDiscountedPrice;
        _settings.DefaultVoiceId = _state.DefaultVoiceId;

        SelectedVoice = Voices.FirstOrDefault(v => v.Id == _settings.DefaultVoiceId) ?? Voices[0];

        ShouldOpenSettingsOnStartup = !_state.HasCompletedFirstRun && !_keyStore.HasKey;

        StatusText = "音频启动中…";

        RefreshHint();
        RebuildRows();
        RefreshBilling();
        RefreshSessionSummary();
        RefreshCacheSummary();

        _pollTimer = new DispatcherTimer(
            TimeSpan.FromMilliseconds(120),
            DispatcherPriority.Normal,
            (_, _) => Poll());
        _pollTimer.Start();
    }

    /// <summary>官方只有两个音色，没有自定义音色、没有语速参数。</summary>
    public static IReadOnlyList<TtsVoice> AvailableVoices { get; } =
    [
        new TtsVoice("stella", "海星 · 女声"),
        new TtsVoice("tide", "暗潮 · 男声"),
    ];

    public IReadOnlyList<TtsVoice> Voices { get; }

    /// <summary>界面上呈现的列表：置顶在前，其余按时间倒序。</summary>
    public ObservableCollection<HistoryRow> Rows { get; } = [];

    /// <summary>计价口径（元 / 10,000 计费字符）。默认折扣价 1.5；设置里可切刊例价 3.0。</summary>
    public decimal YuanPerTenThousandChars => _settings.YuanPerTenThousandChars;

    partial void OnInputChanged(string value) => RefreshBilling();

    /// <summary>给设置窗口用的 ViewModel。窗口由 View 层创建，VM 只提供它。</summary>
    public SettingsViewModel CreateSettingsViewModel()
        => new(_settings, _keyStore, ApplySettings, SpeakSampleAsync);

    /// <summary>设置里的「试听一句」：走完整真实链路（会命中缓存或真的花一次钱）。</summary>
    private async Task<bool> SpeakSampleAsync()
    {
        const string sample = "你好，我是鲸歌。";

        if (!_audio.IsSessionAlive)
        {
            ErrorText = "音频设备还没就绪";
            return false;
        }

        await SpeakAndRecordAsync(
            sample,
            SelectedVoice.Id,
            SelectedVoice.DisplayName,
            BillingEstimator.CountBillingChars(sample))
            .ConfigureAwait(true);

        return true;
    }

    /// <summary>首次运行引导已展示过，记下来，之后不再自动弹设置窗。</summary>
    public void MarkFirstRunCompleted()
    {
        if (_state.HasCompletedFirstRun) return;
        _state.HasCompletedFirstRun = true;
        Persist();
    }

    /// <summary>
    /// 常驻提示。两条都来自实测结论：
    /// 没 Key 时只能播占位音；有 Key 时**每次启动都要在 OOPZ 里重选一次音源**（B 结论）。
    /// </summary>
    private void RefreshHint()
    {
        HintText = _keyStore.HasKey
            ? "别忘了在 OOPZ 的「伴奏来源 → 更多音源」里选一次 WhaleSong —— 实测每次启动都要重选"
            : "还没配置 API Key：点右上角齿轮填一个，否则只能播本地占位音";
    }

    /// <summary>设置保存后立即生效：价格口径、默认音色、以及合成器（Key 改完不用重启）。</summary>
    private void ApplySettings()
    {
        SelectedVoice = Voices.FirstOrDefault(v => v.Id == _settings.DefaultVoiceId) ?? SelectedVoice;

        _state.UseDiscountedPrice = _settings.UseDiscountedPrice;
        _state.DefaultVoiceId = _settings.DefaultVoiceId;
        Persist();

        RefreshBilling();
        RefreshSessionSummary();

        // 合成器名字可能变了（没 Key ↔ 有 Key），状态条与提醒都要跟着更新
        RefreshHint();
        StatusText = _audio.IsSessionAlive
            ? $"音频会话已开 · {_audio.DeviceName} · {_tts.DisplayName}"
            : StatusText;
    }

    public async Task StartAudioAsync()
    {
        try
        {
            await _audio.StartAsync().ConfigureAwait(true);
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

        await SpeakAndRecordAsync(text, SelectedVoice.Id, SelectedVoice.DisplayName, billingChars);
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

    /// <summary>
    /// 置顶的重放入口。命中缓存就直接播（免费）；未命中要先问一句再花钱。
    /// </summary>
    private async Task ReplayAsync(HistoryRecord record)
    {
        if (!_audio.IsSessionAlive)
        {
            ErrorText = "音频设备还没就绪";
            return;
        }

        // 合成器身份也进键：换了合成器（占位音 ↔ 真实接口）就不该命中旧的缓存
        var key = CacheKey.Compute(record.Text, record.VoiceId, _tts.CacheIdentity);

        if (_cache.TryGet(key, out var cached) && cached.Length > 0)
        {
            _audio.StopAndClear();
            _audio.Enqueue(cached);
            IsSpeaking = true;
            return;
        }

        // 占位音不花钱，确认文案不该吓唬人说会扣费
        var cost = _tts.IncursCost ? EstimateCost(record.BillingChars) : 0m;
        var costLine = _tts.IncursCost
            ? $"重新合成将产生约 ¥{cost:F4} 的费用。要继续吗？"
            : "当前是本地占位音，不会产生费用。要继续吗？";

        var confirmed = await _confirm.ConfirmAsync(
            "缓存已失效",
            $"这条的音频缓存已经不在了（可能被 LRU 淘汰，或缓存被清空）。\n\n"
            + $"“{DisplayText(record.Text)}”\n\n"
            + costLine);

        if (!confirmed) return;

        await SpeakAndRecordAsync(record.Text, record.VoiceId, record.VoiceDisplayName, record.BillingChars);
    }

    /// <summary>
    /// 把历史里的一句话填回输入框，并把音色切回当时那个。
    /// 只填不发 —— 让用户改完再按 Enter，避免误触直接花钱。
    /// </summary>
    internal void FillFromHistory(HistoryRecord record)
    {
        Input = record.Text;

        var voice = Voices.FirstOrDefault(v => v.Id == record.VoiceId);
        if (voice is not null) SelectedVoice = voice;
    }

    /// <summary>切换某条记录的置顶状态。</summary>
    private void TogglePin(HistoryRecord record)
    {
        var key = ListOrdering.PairKey(record.Text, record.VoiceId);
        var existing = _state.Pins.FirstOrDefault(p => ListOrdering.PairKey(p.Text, p.VoiceId) == key);

        if (existing is not null)
        {
            _state.Pins.Remove(existing);
        }
        else
        {
            _state.Pins.Add(new PinRecord
            {
                Text = record.Text,
                VoiceId = record.VoiceId,
                VoiceDisplayName = record.VoiceDisplayName,
                BillingChars = record.BillingChars,
                PinnedUtc = DateTimeOffset.UtcNow,
            });
        }

        Persist();
        RebuildRows();
    }

    /// <summary>把当前窗口宽度写回状态。拖拽结束时调用，避免拖动过程中频繁落盘。</summary>
    public void PersistWindowWidth()
    {
        _state.WindowWidth = WindowWidth;
        Persist();
    }

    private async Task SpeakAndRecordAsync(string text, string voiceId, string voiceDisplayName, int billingChars)
    {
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
                .SpeakAsync(text, voiceId, billingChars, cts.Token)
                .ConfigureAwait(true);

            _sessionBillingChars += billingChars;
            if (outcome.CacheHit) _sessionCostSaved += EstimateCost(billingChars);
            else _sessionCost += outcome.CostYuan;

            AppendHistory(new HistoryRecord
            {
                TimestampUtc = DateTimeOffset.UtcNow,
                Text = text,
                VoiceId = voiceId,
                VoiceDisplayName = voiceDisplayName,
                BillingChars = billingChars,
                CostYuan = outcome.CostYuan,
                CacheHit = outcome.CacheHit,
                Cancelled = false,
            });

            IsSpeaking = true;
        }
        catch (OperationCanceledException)
        {
            // 关闭程序时 Dispose() 也会取消在飞请求，那不该被记成一笔花费，
            // 否则每次退出都平白多一条历史和一个费用。
            if (_disposed) return;

            // 被新的请求顶掉了。请求大概率已经发出、服务端可能已计费，
            // 所以按估算计入累计 —— 对费用估算工具来说，少报支出比高估更糟。
            var cost = EstimateCost(billingChars);
            _sessionBillingChars += billingChars;
            _sessionCost += cost;

            AppendHistory(new HistoryRecord
            {
                TimestampUtc = DateTimeOffset.UtcNow,
                Text = text,
                VoiceId = voiceId,
                VoiceDisplayName = voiceDisplayName,
                BillingChars = billingChars,
                CostYuan = cost,
                CacheHit = false,
                Cancelled = true,
            });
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

    internal void AppendHistory(HistoryRecord record)
    {
        // 同一 (文本, 音色) 只留最新一条：历史是「说过的话」清单，不是调用流水账。
        // 旧记录直接替换掉，位置排到最前，避免每次说话都多一行重复内容。
        var key = ListOrdering.PairKey(record.Text, record.VoiceId);
        _history.RemoveAll(h => ListOrdering.PairKey(h.Text, h.VoiceId) == key);

        _history.Insert(0, record);
        if (_history.Count > StateStore.MaxHistoryRecords)
        {
            _history.RemoveRange(StateStore.MaxHistoryRecords, _history.Count - StateStore.MaxHistoryRecords);
        }

        _state.History = _history;
        Persist();
        RebuildRows();
        RefreshSessionSummary();
        RefreshCacheSummary();
    }

    private void Persist()
    {
        _state.History = _history;
        _stateStore.Save(_state);
    }

    /// <summary>按 <see cref="ListOrdering"/> 的规则重建展示集合。</summary>
    private void RebuildRows()
    {
        Rows.Clear();

        foreach (var (history, pin) in ListOrdering.Merge(_history, _state.Pins))
        {
            // 每行自带命令：闭包捕获这条记录，避免 XAML 里写 $parent 路径
            var row = new HistoryRow(
                history,
                pin,
                new AsyncRelayCommand(() => ReplayAsync(history)),
                new RelayCommand(() => TogglePin(history)),
                new RelayCommand(() => FillFromHistory(history)));

            Rows.Add(row);
        }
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
            CacheSummary = "缓存不可用";
            return;
        }

        var count = _cache.Count;
        var usedMb = _cache.TotalBytes / 1024.0 / 1024.0;
        var maxMb = _cache.MaxBytes / 1024.0 / 1024.0;
        CacheSummary = $"缓存 {count} 条 · {usedMb:F1} / {maxMb:F0} MB";
    }

    private static string DisplayText(string text)
        => text.Length <= HistoryRow.MaxDisplayLength
            ? text
            : text[..HistoryRow.MaxDisplayLength] + "…";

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

