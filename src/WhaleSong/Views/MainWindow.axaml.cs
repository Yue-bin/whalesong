using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using WhaleSong.ViewModels;

namespace WhaleSong.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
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
        if (DataContext is not MainWindowViewModel viewModel) return;
        if (!viewModel.ShouldOpenSettingsOnStartup) return;

        viewModel.MarkFirstRunCompleted();
        await OpenSettingsAsync(viewModel);
    }

    private async void OnSettingsClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel) return;
        await OpenSettingsAsync(viewModel);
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
}
