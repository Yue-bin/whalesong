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

            // 有 Key 就走真实接口，没有就退回本地占位音。
            // 让「没配 Key」表现为功能受限而不是启动失败：
            // 界面仍然能用，状态条会写清当前用的是哪个实现。
            var keyStore = new ApiKeyStore();
            var apiKey = keyStore.Load();

            ITtsClient tts = apiKey is null
                ? new ToneTtsClient(audio.SampleRate)
                : new DeepSeekTtsClient(() => apiKey);

            _viewModel = new MainWindowViewModel(audio, tts, cache, stateStore, confirm);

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
