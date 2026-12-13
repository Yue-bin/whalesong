using System;
using Avalonia;

namespace WhaleSongPrototype;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            StartupLog.Write("[FATAL] UnhandledException", e.ExceptionObject as Exception);

        // FirstChance 会抓到所有「抛了但被 catch 掉」的异常 ——
        // COM 激活失败这类错误经常被上层包一层后吞掉，只有这个钩子能看见原始异常。
        AppDomain.CurrentDomain.FirstChanceException += (_, e) =>
            StartupLog.Write("[first-chance] " + e.Exception.GetType().Name);

        try
        {
            StartupLog.Write("=== 启动 ===");
            StartupLog.Write($"OS={Environment.OSVersion} 64bit={Environment.Is64BitProcess} baseDir={AppContext.BaseDirectory}");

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

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
