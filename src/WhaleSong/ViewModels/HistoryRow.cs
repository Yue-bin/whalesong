using System.Linq;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using WhaleSong.Persistence;

namespace WhaleSong.ViewModels;

/// <summary>
/// 历史 / 置顶列表里的一行。
///
/// 每一行只承载「这句话」本身 —— 文本、音色、是否置顶、是否有缓存。
/// 时间戳、字数、单次费用都不显示：那是调用流水账，不是这个清单要表达的东西。
///
/// 每行自带它自己的命令（重放、填入输入框、切换置顶），而不是让 XAML 去从父级 DataContext
/// 里捞命令再传 CommandParameter —— 后者在 compiled bindings 下要写
/// <c>$parent[ItemsControl].((vm:MainWindowViewModel)DataContext).Command</c> 这种
/// 又长又脆的路径。代价只是每行多几个极小的命令对象。
/// </summary>
public sealed partial class HistoryRow : ObservableObject
{
    /// <summary>列表里显示的文本长度上限。ViewModel 的确认框也用它，避免两处各写一个数字。</summary>
    internal const int MaxDisplayLength = 120;

    public HistoryRow(
        HistoryRecord record,
        PinRecord? pin,
        ICommand playCommand,
        ICommand togglePinCommand,
        ICommand fillCommand,
        ICommand deleteCommand)
    {
        Record = record;
        Pin = pin;
        PlayCommand = playCommand;
        TogglePinCommand = togglePinCommand;
        FillCommand = fillCommand;
        DeleteCommand = deleteCommand;

        // partial 属性没有可访问的 _field，只能走属性赋值；
        // 构造期间还没有订阅者，触发一次通知无副作用。
        IsPinned = pin is not null;
    }

    public HistoryRecord Record { get; }

    /// <summary>置顶记录；未置顶时为 null。</summary>
    public PinRecord? Pin { get; }

    public ICommand PlayCommand { get; }

    public ICommand TogglePinCommand { get; }

    /// <summary>点一下把这句话填回输入框（可以改完再回车）。</summary>
    public ICommand FillCommand { get; }

    /// <summary>删除这条记录（会弹二次确认）。</summary>
    public ICommand DeleteCommand { get; }

    [ObservableProperty]
    public partial bool IsPinned { get; set; }

    public bool IsNotPinned => !IsPinned;

    partial void OnIsPinnedChanged(bool value) => OnPropertyChanged(nameof(IsNotPinned));

    // ---- 供 XAML 直接绑定的展示属性 ----

    /// <summary>列表里显示的文本（长了就截断）。</summary>
    public string Text => Record.Text.Length <= MaxDisplayLength
        ? Record.Text
        : Record.Text[..MaxDisplayLength] + "…";

    /// <summary>
    /// 音色名。优先按 VoiceId 映射到当前的两字名 —— 老记录里存的是
    /// 「海星 · 女声」这种带性别的写法，展示时也要收敛成两字名。
    /// </summary>
    public string VoiceDisplayName
    {
        get
        {
            var known = MainWindowViewModel.AvailableVoices.FirstOrDefault(v => v.Id == Record.VoiceId);
            return known?.Name ?? Record.VoiceDisplayName;
        }
    }
}
