using System;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using WhaleSong.ViewModels;

namespace WhaleSong.Views;

public partial class MainWindow : Window
{
    private MainWindowViewModel? _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => AttachViewModel();
    }

    /// <summary>
    /// 无边框窗口要自己实现拖动。这是纯 View 层的事，不该进 ViewModel。
    /// </summary>
    private void OnBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;

        // 点在输入框 / 按钮上时不要抢走它们的交互
        if (e.Source is Control control)
        {
            switch (control.GetType().Name)
            {
                case "TextBox":
                case "TextPresenter":
                case "Button":
                case "ContentPresenter":
                case "ComboBox":
                case "ComboBoxItem":
                    return;
            }
        }

        BeginMoveDrag(e);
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
