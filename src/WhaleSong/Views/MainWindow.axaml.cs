using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using WhaleSong.ViewModels;

namespace WhaleSong.Views;

public partial class MainWindow : Window
{
    private MainWindowViewModel? _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => AttachViewModel();

        // 用代码订阅粘贴事件（XAML 属性写法报 AVLN3000：事件签名是 PastingFromClipboardEventArgs，
        // 而 XAML 编译器只认 EventHandler<RoutedEventArgs> 形式）。
        InputBox.PastingFromClipboard += OnInputPastingFromClipboard;
    }

    /// <summary>
    /// 无边框窗口要自己实现拖动。这是纯 View 层的事，不该进 ViewModel。
    /// </summary>
    private void OnBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;

        // 点在交互控件上时不要抢走它的点击
        if (IsInsideInteractiveControl(e.Source as Visual)) return;

        BeginMoveDrag(e);
    }

    /// <summary>
    /// 沿视觉树往上走，判断这个点是不是落在交互控件里。
    ///
    /// ⚠️ 不能只比较 <c>e.Source</c> 的类型名：点 ComboBox 时，Source 往往是它内部的
    /// TextBlock/ContentPresenter，按类型名白名单匹配不到，于是走了 BeginMoveDrag——
    /// 实测表现就是**音色下拉框点不开**。必须沿祖先链找，找到任何交互控件就放行。
    /// </summary>
    internal static bool IsInsideInteractiveControl(Visual? source)
    {
        for (var current = source; current is not null; current = current.GetVisualParent())
        {
            switch (current)
            {
                case TextBox:
                case ComboBox:       // Avalonia 12 里 ComboBoxItem 派生自 ComboBox，一并覆盖
                case ToggleButton:   // 必须排在 Button 前面：ToggleButton 继承自 Button
                case Button:
                case Slider:
                case ScrollBar:
                    return true;
            }

            if (current is Window) break;
        }

        return false;
    }

    /// <summary>
    /// 首次运行自动弹一次设置窗，把「没有 Key 就什么都不会发生」这件事挡在最前面。
    /// 只弹一次：弹之前就把标记落盘，即使用户当场关掉也不会反复骚扰。
    /// </summary>
    private async void OnWindowOpened(object? sender, EventArgs e)
    {
        AttachViewModel();

        if (_viewModel is null) return;
        if (!_viewModel.ShouldOpenSettingsOnStartup) return;

        _viewModel.MarkFirstRunCompleted();
        await OpenSettingsAsync(_viewModel);
    }

    private async void OnSettingsClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is null) return;
        await OpenSettingsAsync(_viewModel);
    }

    /// <summary>
    /// 无边框窗口没有系统标题栏，关闭按钮只能自己画一个。
    /// 关掉主窗即退出整个应用（托盘图标随之消失）。
    /// </summary>
    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    /// <summary>点了历史行的正文：把焦点交给输入框（文字已经由 FillCommand 填进去了）。</summary>
    private void OnHistoryRowClick(object? sender, RoutedEventArgs e) => InputBox?.Focus();

    /// <summary>
    /// 粘贴多行文本时接管默认行为。
    ///
    /// 默认（AcceptsReturn=False）会在**第一个换行处截断** —— 整段粘贴只剩第一行，
    /// 用户实测踩过。这里把换行折成一个空格再插到当前选区，内容一个字都不丢；
    /// 单行文本仍走默认行为。
    ///
    /// Avalonia 12 的两个事实：事件声明是 EventHandler&lt;RoutedEventArgs&gt;
    /// （实际抛出 PastingFromClipboardEventArgs，需要模式匹配下来）；
    /// IClipboard 也不再有 GetTextAsync，改为 TryGetDataAsync() + TryGetTextAsync()。
    /// </summary>
    private async void OnInputPastingFromClipboard(object? sender, RoutedEventArgs e)
    {
        if (e is not PastingFromClipboardEventArgs pasting) return;

        string? text;
        try
        {
            var clipboard = pasting.Clipboard;
            if (clipboard is null) return;

            using var data = await clipboard.TryGetDataAsync();
            if (data is null) return;
            text = await data.TryGetTextAsync();
        }
        catch
        {
            return;
        }

        if (string.IsNullOrEmpty(text)) return;
        if (text.IndexOf('\r') < 0 && text.IndexOf('\n') < 0) return;

        e.Handled = true;

        var normalized = NormalizePastedText(text);
        var box = InputBox;
        var current = box.Text ?? string.Empty;
        var start = Math.Clamp(Math.Min(box.SelectionStart, box.SelectionEnd), 0, current.Length);
        var end = Math.Clamp(Math.Max(box.SelectionStart, box.SelectionEnd), start, current.Length);

        box.Text = current[..start] + normalized + current[end..];
        box.CaretIndex = start + normalized.Length;
    }

    /// <summary>
    /// 把一段多行文本折成单行：每个换行（连同它前后的空白）折成一个空格。
    /// 纯函数，便于单测。
    /// </summary>
    internal static string NormalizePastedText(string text)
    {
        var builder = new System.Text.StringBuilder(text.Length);
        var pendingBreak = false;

        foreach (var ch in text)
        {
            if (ch is '\r' or '\n')
            {
                pendingBreak = true;

                // 换行前面的空白一并吃掉，避免拼出多个空格
                while (builder.Length > 0 && char.IsWhiteSpace(builder[^1])) builder.Length--;
                continue;
            }

            if (pendingBreak)
            {
                if (char.IsWhiteSpace(ch)) continue; // 换行后的缩进也吃掉
                if (builder.Length > 0) builder.Append(' ');
                pendingBreak = false;
            }

            builder.Append(ch);
        }

        return builder.ToString();
    }

    /// <summary>
    /// 窗口由 View 层创建，ViewModel 只负责提供它的 ViewModel ——
    /// 这样 VM 里不出现任何 Window 类型。
    /// </summary>
    private async System.Threading.Tasks.Task OpenSettingsAsync(MainWindowViewModel viewModel)
    {
        try
        {
            var window = new SettingsWindow { DataContext = viewModel.CreateSettingsViewModel() };
            await window.ShowDialog(this);
        }
        catch (Exception)
        {
            // 设置窗打不开不该影响播报
        }
    }

    /// <summary>把 ViewModel 的状态接到窗口行为上（点击穿透需要 Win32 调用）。</summary>
    private void AttachViewModel()
    {
        var incoming = DataContext as MainWindowViewModel;
        if (ReferenceEquals(incoming, _viewModel)) return;

        if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        _viewModel = incoming;

        if (_viewModel is not null) _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        ApplyClickThrough();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.IsClickThrough)) ApplyClickThrough();
    }

    private void ApplyClickThrough()
    {
        var enabled = _viewModel?.IsClickThrough ?? false;

        // 双保险：IsHitTestVisible 管 Avalonia 自己的命中测试，
        // 扩展样式管窗口消息是否转发给下层窗口。只设一个会出现
        // 「能点但没反应」或「看起来透明却仍然吃掉鼠标」的半吊子状态。
        IsHitTestVisible = !enabled;

        if (OperatingSystem.IsWindows() && TryGetPlatformHandle() is { } handle)
        {
            WindowInteraction.SetClickThrough(handle.Handle, enabled);
        }
    }

    // ---------------- 右边缘拉伸 ----------------

    private bool _resizing;
    private double _resizeStartWidth;
    private double _resizeStartPointerX;

    private void OnResizeGripPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;

        _resizing = true;
        _resizeStartWidth = Bounds.Width;
        _resizeStartPointerX = e.GetPosition(this).X;

        // 捕获指针：拖出窗口范围也要继续收到 PointerMoved
        e.Pointer.Capture(sender as IInputElement);
        e.Handled = true;
    }

    private void OnResizeGripMoved(object? sender, PointerEventArgs e)
    {
        if (!_resizing) return;

        // 用「相对窗口左边界」的坐标做差值：拉伸右边时左边界不动，
        // 所以指针位移就等于宽度变化。这样不必换算 DPI 缩放（125% 下也准）。
        var delta = e.GetPosition(this).X - _resizeStartPointerX;

        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.WindowWidth = Math.Clamp(
                _resizeStartWidth + delta,
                MainWindowViewModel.MinWindowWidth,
                MainWindowViewModel.MaxWindowWidth);
        }

        e.Handled = true;
    }

    private void OnResizeGripReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_resizing) return;

        _resizing = false;
        e.Pointer.Capture(null);

        // 拖动过程中不落盘，松手时存一次，跨重启保留宽度
        if (DataContext is MainWindowViewModel viewModel) viewModel.PersistWindowWidth();

        e.Handled = true;
    }
}
