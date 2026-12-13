using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using WhaleSong.ViewModels;

namespace WhaleSong.Views;

/// <summary>
/// <see cref="IConfirmDialog"/> 的 Avalonia 实现：找到主窗口作为 owner，弹模态小窗。
/// </summary>
public sealed class AvaloniaConfirmDialog : IConfirmDialog
{
    public async Task<bool> ConfirmAsync(string title, string message)
    {
        var owner = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)
            ?.MainWindow;

        // 没有 owner 就没法弹模态；此时一律按「不确认」处理，宁可什么都不做也不要擅自花钱
        if (owner is null) return false;

        var dialog = new ConfirmSpeakWindow(title, message);
        return await dialog.ShowDialog<bool>(owner).ConfigureAwait(true);
    }
}
