using System;
using System.IO;
using WhaleSong.Cache;
using WhaleSong.Persistence;
using WhaleSong.Security;
using WhaleSong.Speech;
using WhaleSong.Tts;
using WhaleSong.ViewModels;

namespace WhaleSong.Tests.Ui;

/// <summary>
/// 给界面测试准备一个「所有外部依赖都被替换掉」的 ViewModel。
/// 不碰真实音频设备、不碰真实 %LOCALAPPDATA%、不联网。
/// </summary>
internal sealed class UiTestContext : IDisposable
{
    private readonly string _dir;

    /// <param name="confirm">确认框；不传时用「永远确认」。需要测「拒绝」的用例自己传一个。</param>
    /// <param name="firstRunCompleted">是否预先把「首启引导已完成」写进去；测引导条时传 false。</param>
    public UiTestContext(IConfirmDialog? confirm = null, bool firstRunCompleted = true)
    {
        _dir = TestPaths.CreateTempDirectory("ui");

        StateStore = new StateStore(Path.Combine(_dir, "state.json"));
        StateStore.Save(new AppState { HasCompletedFirstRun = firstRunCompleted });

        Cache = new AudioCache(Path.Combine(_dir, "cache"));
        KeyStore = new ApiKeyStore(
            Path.Combine(_dir, "apikey.bin"),
            Path.Combine(_dir, "apikey-fallback.bin"));

        ViewModel = new MainWindowViewModel(
            new FakeAudioOutput(),
            new FakeTtsClient(),
            Cache,
            StateStore,
            confirm ?? new AlwaysConfirmDialog(),
            new AppSettings(),
            KeyStore);
    }

    public StateStore StateStore { get; }

    public AudioCache Cache { get; }

    public ApiKeyStore KeyStore { get; }

    public MainWindowViewModel ViewModel { get; }

    /// <summary>仓库根目录：靠 CHANGELOG.md 往上找，避免写死盘符。</summary>
    public static string RepoRoot
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CHANGELOG.md")))
                dir = dir.Parent;

            return dir?.FullName ?? AppContext.BaseDirectory;
        }
    }

    /// <summary>截图输出目录（artifacts/ 已被 gitignore）。</summary>
    public static string ArtifactDirectory
    {
        get
        {
            var dir = Path.Combine(RepoRoot, "artifacts", "ui");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public void Dispose() => TestPaths.TryDelete(_dir);
}
