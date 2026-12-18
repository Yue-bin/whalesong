using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Themes.Fluent2;

// 告诉 Avalonia.Headless.XUnit 用哪个 AppBuilder 初始化无头应用。
// 定义在程序集级别，整个测试进程只初始化一次。
[assembly: AvaloniaTestApplication(typeof(WhaleSong.Tests.Ui.TestAppBuilder))]

namespace WhaleSong.Tests.Ui;

/// <summary>
/// 测试专用的 Application：只装主题，不建窗口、不开音频设备。
///
/// 为什么不用产品里的 <see cref="WhaleSong.App"/>：它的
/// OnFrameworkInitializationCompleted 会创建真实的 WASAPI 输出与状态存储，
/// 在无头环境里既没必要也不可靠。测试要的是「同一套 XAML + 同一套主题」。
/// </summary>
public sealed class TestApp : Application
{
    public override void Initialize()
    {
        // 必须和产品 App.axaml 保持一致：产品强制深色主题。
        // 之前这里只装了 Fluent2Theme、没设 RequestedThemeVariant，
        // 无头测试按浅色主题渲染，截图里的 ComboBox 等默认控件是白底 ——
        // 那是测试环境和真实应用不一致，不是产品的问题。
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new Fluent2Theme());
    }
}

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<TestApp>()
            // UseSkia 必须显式挂上：UseHeadlessDrawing=false 只表示「走真实渲染」，
            // 但真正提供 IPlatformRenderInterface 的是 Skia。
            // 少了这一句，连 Fluent2Theme 加载资源（要解析 StreamGeometry）都会抛
            // InvalidOperationException: Unable to locate 'Avalonia.Platform.IPlatformRenderInterface'。
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
