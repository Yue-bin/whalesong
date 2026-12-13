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
    /// 打开设置窗口。窗口由 View 层创建，ViewModel 只负责提供它的 ViewModel ——
    /// 这样 VM 里不出现任何 Window 类型。
    /// </summary>
    private async void OnSettingsClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel) return;

        try
        {
            var window = new SettingsWindow { DataContext = viewModel.CreateSettingsViewModel() };
            await window.ShowDialog(this);
        }
        catch (Exception)
        {
            // 设置窗口打不开不该影响播报；这里吞掉即可（异常会进 Avalonia 的日志）
        }
    }
}
