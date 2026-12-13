using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using WhaleSong.Audio;
using WhaleSong.Cache;
using WhaleSong.Persistence;
using WhaleSong.Security;
using WhaleSong.Tts;
using WhaleSong.ViewModels;
using WhaleSong.Views;

namespace WhaleSong;

public partial class App : Application
{
    private MainWindowViewModel? _viewModel;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // 组合根（composition root）。目前手写；页面多起来之后再考虑接
            // Microsoft.Extensions.DependencyInjection —— 现在引一个 DI 容器
            // 换来的只是更长的构造函数调用，不划算。
            var audio = new WasapiAudioOutput();
            var cache = AudioCache.CreateDefault();
            var stateStore = StateStore.CreateDefault();
            var confirm = new AvaloniaConfirmDialog();
            var settings = new AppSettings();
            var keyStore = new ApiKeyStore();

            // 用 FallbackTtsClient 而不是启动时二选一：Key 可以在设置里随时填/清，
            // 每次请求现取才能做到「填完立即生效、不用重启」。
            ITtsClient tts = new FallbackTtsClient(() => keyStore.Load(), audio.SampleRate);

            _viewModel = new MainWindowViewModel(
                audio, tts, cache, stateStore, confirm, settings, keyStore);

            var window = new MainWindow { DataContext = _viewModel };
            desktop.MainWindow = window;
            desktop.ShutdownRequested += (_, _) => _viewModel?.Dispose();

            // 不 await：让窗口先出来，音频在后台就绪；失败显示在状态条上而不是崩掉。
            // 音频要尽早开 —— 目标进程没有渲染流时，OOPZ 的进程采集只能拿到静音。
            _ = _viewModel.StartAudioAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
