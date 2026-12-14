using System;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using WhaleSong.Persistence;

namespace WhaleSong.ViewModels;

/// <summary>
/// 历史 / 置顶列表里的一行。
///
/// 每行自带它自己的两个命令（重放、切换置顶），而不是让 XAML 去从父级 DataContext
/// 里捞命令再传 CommandParameter —— 后者在 compiled bindings 下要写
/// <c>$parent[ItemsControl].((vm:MainWindowViewModel)DataContext).Command</c> 这种
/// 又长又脆的路径。代价只是每行多两个极小的命令对象。
/// </summary>
public sealed partial class HistoryRow : ObservableObject
{
    /// <summary>列表里显示的文本长度上限。ViewModel 的确认框也用它，避免两处各写一个数字。</summary>
    internal const int MaxDisplayLength = 120;

    public HistoryRow(HistoryRecord record, PinRecord? pin, ICommand playCommand, ICommand togglePinCommand)
    {
        Record = record;
        Pin = pin;
        PlayCommand = playCommand;
        TogglePinCommand = togglePinCommand;

        // partial 属性没有可访问的 _field，只能走属性赋值；
        // 构造期间还没有订阅者，触发一次通知无副作用。
        IsPinned = pin is not null;
    }

    public HistoryRecord Record { get; }

    /// <summary>置顶记录；未置顶时为 null。</summary>
    public PinRecord? Pin { get; }

    public ICommand PlayCommand { get; }

    public ICommand TogglePinCommand { get; }

    [ObservableProperty]
    public partial bool IsPinned { get; set; }

    public bool IsNotPinned => !IsPinned;

    partial void OnIsPinnedChanged(bool value) => OnPropertyChanged(nameof(IsNotPinned));

    // ---- 供 XAML 直接绑定的展示属性 ----

    public string Time => Record.Time;

    /// <summary>列表里显示的文本（长了就截断）。</summary>
    public string Text => Record.Text.Length <= MaxDisplayLength
        ? Record.Text
        : Record.Text[..MaxDisplayLength] + "…";

    public string VoiceDisplayName => Record.VoiceDisplayName;

    public string CharsText => $"{Record.BillingChars:N0} 字";

    public string CostText => $"¥{Record.CostYuan:F4}";

    public bool CacheHit => Record.CacheHit;

    public bool Cancelled => Record.Cancelled;
}
