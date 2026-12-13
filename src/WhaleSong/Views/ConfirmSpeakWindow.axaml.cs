using Avalonia.Controls;
using Avalonia.Interactivity;

namespace WhaleSong.Views;

/// <summary>
/// 一个极简确认框，只用来问「缓存失效了，要不要重新合成并花钱」。
/// 用 <see cref="Window.ShowDialog{TResult}"/> 返回用户的选择。
/// </summary>
public partial class ConfirmSpeakWindow : Window
{
    public ConfirmSpeakWindow()
    {
        InitializeComponent();
    }

    public ConfirmSpeakWindow(string title, string message) : this()
    {
        Title = title;
        MessageText.Text = message;
    }

    private void OnConfirm(object? sender, RoutedEventArgs e) => Close(true);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
}
