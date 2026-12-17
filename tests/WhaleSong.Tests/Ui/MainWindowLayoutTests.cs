using System;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using WhaleSong.ViewModels;
using WhaleSong.Views;
using Xunit;

namespace WhaleSong.Tests.Ui;

/// <summary>
/// 界面回归测试：用无头 Skia 真实渲染窗口，既截图存档，也对布局做断言。
///
/// 为什么要做成测试而不是「手工截图看一眼」：
///   1. 布局溢出（子元素被推出父容器）是**静默**故障 —— 界面照常出现，只是少了几个按钮，
///      人眼很容易漏看；断言能直接抓住它。
///   2. 无头渲染不依赖 DPI、窗口可见性、桌面会话，能在 CI 跑。
///      手搓的 PrintWindow 方案在 125% 缩放下会把窗口截掉一半（实测踩过）。
///
/// 截图落在 artifacts/ui/（已 gitignore），供人复核视觉细节。
/// </summary>
public sealed class MainWindowLayoutTests
{
    /// <summary>显示窗口并推进布局/渲染，直到可以取帧。</summary>
    private static MainWindow ShowWindow(UiTestContext ctx)
    {
        var window = new MainWindow { DataContext = ctx.ViewModel };
        window.Show();

        // 无头环境没有真实帧循环，必须手动推两次：一次布局、一次渲染
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();

        return window;
    }

    private static void SaveScreenshot(Window window, string fileName)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);

        var path = Path.Combine(UiTestContext.ArtifactDirectory, fileName);

        // 用带 BitmapEncoderOptions 的重载：无参的 Save(string) 在 Avalonia 12 已标记过时
        frame!.Save(path, PngBitmapEncoderOptions.Default);

        Assert.True(File.Exists(path), $"截图没写出来：{path}");
        Assert.True(new FileInfo(path).Length > 1000, $"截图太小，可能是空位图：{path}");
    }

    /// <summary>
    /// 统计不透明像素占比。用途是阳性对照：若 <c>UseHeadlessDrawing</c> 被误设为 true，
    /// 渲染管线不跑，帧会是全透明 —— 此时截图测试必须失败而不是悄悄通过。
    /// </summary>
    private static double OpaqueRatio(WriteableBitmap frame)
    {
        using var locked = frame.Lock();

        var width = locked.Size.Width;
        var height = locked.Size.Height;
        var stride = locked.RowBytes;

        var buffer = new byte[stride * height];
        Marshal.Copy(locked.Address, buffer, 0, buffer.Length);

        long opaque = 0;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var alpha = buffer[y * stride + x * 4 + 3];
                if (alpha > 200) opaque++;
            }
        }

        return (double)opaque / (width * height);
    }

    [AvaloniaFact]
    public void CollapsedWindow_RendersOpaqueContent()
    {
        using var ctx = new UiTestContext();
        var window = ShowWindow(ctx);

        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);

        // 窗口背景是不透明的深色，正常渲染下绝大多数像素都该不透明
        Assert.True(OpaqueRatio(frame!) > 0.8,
            "渲染结果几乎全透明 —— 无头渲染没真正跑起来（检查 UseHeadlessDrawing 是否为 false）");

        SaveScreenshot(window, "main-collapsed.png");
    }

    /// <summary>
    /// 这条是本次修复的回归点：右侧操作组曾经因为用 DockPanel 而被推出窗口外，
    /// 界面上只看得见一个播放按钮。
    /// </summary>
    [AvaloniaFact]
    public void ActionsPanel_StaysInsideTheBar()
    {
        using var ctx = new UiTestContext();
        var window = ShowWindow(ctx);

        var bar = window.FindControl<Grid>("BarGrid");
        var actions = window.FindControl<StackPanel>("ActionsPanel");

        Assert.NotNull(bar);
        Assert.NotNull(actions);

        // Bounds 是相对父容器的，所以直接和父容器宽度比
        Assert.True(actions!.Bounds.Right <= bar!.Bounds.Width + 0.5,
            $"右侧操作组溢出父容器：right={actions.Bounds.Right:F1}，可用={bar.Bounds.Width:F1}");

        Assert.True(actions.Bounds.Width > 200,
            $"右侧操作组宽度异常偏小（{actions.Bounds.Width:F1}），可能被挤压");
    }

    [AvaloniaFact]
    public void WindowHeight_IsEnoughForAllRows()
    {
        using var ctx = new UiTestContext();
        var window = ShowWindow(ctx);

        var root = window.FindControl<Grid>("RootGrid");
        Assert.NotNull(root);

        Assert.True(root!.DesiredSize.Height <= window.Bounds.Height + 0.5,
            $"内容需要 {root.DesiredSize.Height:F1} 高，窗口只有 {window.Bounds.Height:F1} —— 底部会被切掉");
    }

    [AvaloniaFact]
    public void ExpandingHistory_GrowsWindowAndShowsPanel()
    {
        using var ctx = new UiTestContext();
        var window = ShowWindow(ctx);

        var collapsedHeight = window.Bounds.Height;

        ctx.ViewModel.ToggleHistoryCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();

        var panel = window.FindControl<Border>("HistoryPanel");
        Assert.NotNull(panel);
        Assert.True(panel!.IsVisible, "展开历史后 HistoryPanel 仍不可见");

        Assert.True(window.Bounds.Height > collapsedHeight,
            $"展开后窗口没有变高：{collapsedHeight:F1} -> {window.Bounds.Height:F1}");

        SaveScreenshot(window, "main-expanded.png");
    }

    /// <summary>点击穿透是「单向门」：开启后本窗口不再接收鼠标事件，必须能通过状态复原。</summary>
    [AvaloniaFact]
    public void ClickThrough_TogglesWindowHitTest()
    {
        using var ctx = new UiTestContext();
        var window = ShowWindow(ctx);

        ctx.ViewModel.IsClickThrough = true;
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.IsHitTestVisible);
        SaveScreenshot(window, "main-clickthrough.png");

        ctx.ViewModel.IsClickThrough = false;
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.IsHitTestVisible);
    }

    /// <summary>
    /// 窗口可拉伸到最小宽度，且最小宽度下右侧操作组依然不能溢出。
    /// 这是「缩小窗口会不会把按钮挤出去」的回归点。
    /// </summary>
    [AvaloniaFact]
    public void AtMinimumWidth_ActionsStillFit()
    {
        using var ctx = new UiTestContext();
        ctx.ViewModel.WindowWidth = MainWindowViewModel.MinWindowWidth;

        var window = ShowWindow(ctx);

        var bar = window.FindControl<Grid>("BarGrid");
        var actions = window.FindControl<StackPanel>("ActionsPanel");

        Assert.NotNull(bar);
        Assert.NotNull(actions);

        Assert.True(actions!.Bounds.Right <= bar!.Bounds.Width + 0.5,
            $"最小宽度下右侧操作组溢出：right={actions.Bounds.Right:F1}，可用={bar.Bounds.Width:F1}");

        SaveScreenshot(window, "main-min-width.png");
    }

    [AvaloniaFact]
    public void ResizeGrip_IsPresentAtRightEdge()
    {
        using var ctx = new UiTestContext();
        var window = ShowWindow(ctx);

        var grip = window.FindControl<Border>("ResizeGrip");
        var root = window.FindControl<Grid>("RootGrid");
        Assert.NotNull(grip);
        Assert.NotNull(root);

        Assert.True(grip!.Bounds.Width > 0, "拉伸握把宽度为 0，等于不存在");

        // 和 RootGrid 比而不是和窗口比：根 Border 有 1px 边框，RootGrid 比窗口窄 2px
        Assert.True(grip.Bounds.Right >= root!.Bounds.Width - 1,
            $"拉伸握把没有贴在右边缘：right={grip.Bounds.Right:F1}，RootGrid 宽={root.Bounds.Width:F1}");
    }
}
