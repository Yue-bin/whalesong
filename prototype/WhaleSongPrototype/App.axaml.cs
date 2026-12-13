using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using WhaleSongPrototype.Audio;
using WhaleSongPrototype.ViewModels;
using WhaleSongPrototype.Views;

namespace WhaleSongPrototype;

public partial class App : Application
{
    private MainWindowViewModel? _viewModel;

    public override void Initialize()
    {
        StartupLog.Write("App.Initialize 开始（加载 App.axaml）");
        AvaloniaXamlLoader.Load(this);
        StartupLog.Write("App.Initialize 完成");
    }

    public override void OnFrameworkInitializationCompleted()
    {
        StartupLog.Write($"OnFrameworkInitializationCompleted，Lifetime={ApplicationLifetime?.GetType().Name ?? "null"}");

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // 音频会话要尽早开：OOPZ 的「更多音源」是从「活动的音频会话」里枚举进程的，
            // 一个从没渲染过音频的进程根本不会出现在列表里。
            // 但打开设备是异步的（默认设备流路由异步激活），所以不能在 UI 线程上同步等。
            var audio = new WasapiAudioOutput();

            _viewModel = new MainWindowViewModel(audio);
            var window = new MainWindow { DataContext = _viewModel };
            window.Opened += (_, _) => StartupLog.Write("MainWindow.Opened —— 窗口已显示");
            desktop.MainWindow = window;
            desktop.ShutdownRequested += (_, _) => _viewModel?.Dispose();

            // 不 await：让窗口先出来，音频在后台就绪。
            // 内部已自带 try/catch，失败会显示在状态条上而不是崩掉。
            _ = _viewModel.StartAudioAsync();

            StartupLog.Write("MainWindow 已挂到 Lifetime，音频启动已排队");
        }

        base.OnFrameworkInitializationCompleted();
        StartupLog.Write("OnFrameworkInitializationCompleted 结束");
    }
}
