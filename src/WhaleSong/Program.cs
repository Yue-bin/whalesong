using System;
using Avalonia;
using WhaleSong.Diagnostics;

namespace WhaleSong;

internal static class Program
{
    // 在这个方法被调用之前不要使用任何 Avalonia 或第三方 API：一切尚未初始化
    [STAThread]
    public static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            StartupLog.Write("[FATAL] UnhandledException", e.ExceptionObject as Exception);

        // 只记「抛了但被 catch 掉」的异常类型名。COM 激活失败这类错误常被上层
        // 包一层再吞掉，没有这个钩子就只能看到最终那个没有信息量的异常。
        AppDomain.CurrentDomain.FirstChanceException += (_, e) =>
            StartupLog.Write("[first-chance] " + e.Exception.GetType().Name);

        try
        {
            StartupLog.Write("=== 启动 ===");
            var exitCode = BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            StartupLog.Write($"=== 正常退出 exitCode={exitCode} ===");
            return exitCode;
        }
        catch (Exception ex)
        {
            StartupLog.Write("[FATAL] Main 抛出", ex);
            return 1;
        }
    }

    // 不要删除：可视化设计器也会调用这个方法
    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>()
            .UsePlatformDetect();

#if DEBUG
        builder = builder.WithDeveloperTools();
#endif

        // 不用 WithInterFont()：Inter 没有中文字形，本项目界面以中文为主，
        // 字体由各视图上的 FontFamily 指定（微软雅黑 + Segoe UI 回退）。
        return builder.LogToTrace();
    }
}
