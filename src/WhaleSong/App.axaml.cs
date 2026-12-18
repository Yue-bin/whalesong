using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using WhaleSong.Audio;
using WhaleSong.Cache;
using WhaleSong.Diagnostics;
using WhaleSong.Persistence;
using WhaleSong.Security;
using WhaleSong.Tts;
using WhaleSong.ViewModels;
using WhaleSong.Views;

namespace WhaleSong;

public partial class App : Application
{
    private MainWindowViewModel? _viewModel;
    private MainWindow? _mainWindow;
    private TrayIcon? _trayIcon;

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

            _mainWindow = new MainWindow { DataContext = _viewModel };
            desktop.MainWindow = _mainWindow;
            desktop.ShutdownRequested += (_, _) => _viewModel?.Dispose();

            SetupTrayIcon(desktop);

            // 不 await：让窗口先出来，音频在后台就绪；失败显示在状态条上而不是崩掉。
            // 音频要尽早开 —— 目标进程没有渲染流时，OOPZ 的进程采集只能拿到静音。
            _ = _viewModel.StartAudioAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// 托盘图标。
    ///
    /// 它不只是「锦上添花」：点击穿透是**单向门** —— 开启后本窗口不再接收鼠标事件，
    /// 界面上所有按钮都点不到。托盘菜单里的「切换点击穿透」是唯一能关掉它的入口，
    /// 所以托盘是这个功能的前提，不是可选项。
    /// </summary>
    private void SetupTrayIcon(IClassicDesktopStyleApplicationLifetime desktop)
    {
        try
        {
            var icon = new WindowIcon(AssetLoader.Open(new Uri("avares://WhaleSong/Assets/logo.ico")));

            var toggleWindowItem = new NativeMenuItem("显示 / 隐藏窗口");
            toggleWindowItem.Click += (_, _) => ToggleWindowVisibility();

            var clickThroughItem = new NativeMenuItem("切换点击穿透");
            clickThroughItem.Click += (_, _) => ToggleClickThrough();

            var exitItem = new NativeMenuItem("退出");
            exitItem.Click += (_, _) => desktop.Shutdown();

            var menu = new NativeMenu();
            menu.Items.Add(toggleWindowItem);
            menu.Items.Add(clickThroughItem);
            menu.Items.Add(new NativeMenuItemSeparator());
            menu.Items.Add(exitItem);

            _trayIcon = new TrayIcon
            {
                Icon = icon,
                ToolTipText = "WhaleSong",
                Menu = menu,
                IsVisible = true,
            };
            _trayIcon.Clicked += (_, _) => ToggleWindowVisibility();

            TrayIcon.SetIcons(this, new TrayIcons { _trayIcon });

            StartupLog.Write("托盘图标已创建");
        }
        catch (Exception ex)
        {
            // 托盘不可用不该让主流程起不来；只是点击穿透会没有出口，故记录醒目一点
            StartupLog.Write("[warn] 托盘图标创建失败 —— 点击穿透将无法从界面外关闭", ex);
        }
    }

    private void ToggleWindowVisibility()
    {
        if (_mainWindow is null) return;

        if (_mainWindow.IsVisible)
        {
            _mainWindow.Hide();
            return;
        }

        _mainWindow.Show();

        // 从托盘唤回时要抢回焦点，否则窗口出现了但还在别的窗口后面
        _mainWindow.Activate();
    }

    private void ToggleClickThrough()
    {
        if (_mainWindow?.DataContext is MainWindowViewModel viewModel)
        {
            viewModel.IsClickThrough = !viewModel.IsClickThrough;
        }
    }
}
