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
    private const int WS_EX_LAYERED = 0x00080000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    public static void SetClickThrough(IntPtr hWnd, bool enabled)
    {
        if (hWnd == IntPtr.Zero) return;

        var exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);

        if (enabled)
        {
            exStyle |= WS_EX_TRANSPARENT | WS_EX_LAYERED;
        }
        else
        {
            exStyle &= ~(WS_EX_TRANSPARENT | WS_EX_LAYERED);
        }

        SetWindowLong(hWnd, GWL_EXSTYLE, exStyle);
    }
}
