using System;
using System.Runtime.InteropServices;

namespace WhaleSong.Views;

/// <summary>
/// 窗口的 Win32 交互：点击穿透。
///
/// 用法场景：这个小条浮在游戏/视频上面时，有时候希望「看得到但点不到它」，
/// 鼠标直接穿过去操作后面的窗口。靠扩展样式 <c>WS_EX_TRANSPARENT | WS_EX_LAYERED</c> 实现。
///
/// 实现参考了同机另一个项目（mote）里已经跑通的写法，保持一致以免各自踩坑。
///
/// ⚠️ 开启穿透后本窗口**不再接收任何鼠标事件**，因此必须有窗口外的入口来关掉它 ——
/// 本项目是托盘菜单里的「切换点击穿透」。没有托盘的话这个功能等于单向门。
/// </summary>
internal static class WindowInteraction
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    public static void SetClickThrough(IntPtr hWnd, bool enabled)
    {
        if (hWnd == IntPtr.Zero) return;

        var exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);

        // 只动 WS_EX_TRANSPARENT，**不要碰 WS_EX_LAYERED**。
        //
        // 依据：本窗口用 TransparencyLevelHint="Transparent"，分层窗口样式是
        // Avalonia 自己在管的。参照实现的写法是「开启时置两个位、关闭时清两个位」，
        // 那个项目没有透明窗口所以没事；照搬到这里会把 Avalonia 设的 WS_EX_LAYERED
        // 一起清掉，透明渲染就坏了。
        // 单独置 WS_EX_TRANSPARENT 足以让窗口不参与命中测试。
        if (enabled)
        {
            exStyle |= WS_EX_TRANSPARENT;
        }
        else
        {
            exStyle &= ~WS_EX_TRANSPARENT;
        }

        SetWindowLong(hWnd, GWL_EXSTYLE, exStyle);
    }
}
