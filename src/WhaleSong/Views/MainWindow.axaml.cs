using Avalonia.Controls;
using Avalonia.Input;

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
}
