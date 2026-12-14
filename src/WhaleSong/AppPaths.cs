using System;
using System.IO;
using WhaleSong.Diagnostics;

namespace WhaleSong;

/// <summary>
/// 本地数据目录的解析。
///
/// 为什么需要它：把路径写死成 <c>%LOCALAPPDATA%\WhaleSong</c> 时，只要进程的写权限受限
/// （受限令牌、组策略重定向、只读配置目录、漫游配置文件异常…）就会直接失败。
/// 实测踩过：某次运行里连 API Key 都存不进去，报的是「Access to the path ... denied」，
/// 而目录本身的 ACL 完全正常 —— 受限的是进程。
///
/// 所以这里按顺序探测候选目录，取**第一个真正可写**的：
///   1. %LOCALAPPDATA%\WhaleSong   —— 常规位置
///   2. %APPDATA%\WhaleSong        —— 本地目录被策略挡住时
///   3. exe 同目录 \data           —— 便携模式（U 盘、绿色版）
///   4. %TEMP%\WhaleSong           —— 最后的兜底
///
/// 探测不只是「能创建目录」，还实际写一个探针文件 —— 目录存在但不可写是最常见的情况。
/// </summary>
internal static class AppPaths
{
    private const string FolderName = "WhaleSong";
    private const string ProbeFileName = ".write-probe";

    private static readonly Lazy<string> DataDirectoryLazy = new(ResolveDataDirectory, isThreadSafe: true);

    /// <summary>第一个可写的本地数据目录。全部不可写时返回首选路径，由各存储自行降级。</summary>
    public static string DataDirectory => DataDirectoryLazy.Value;

    public static string CacheDirectory => Path.Combine(DataDirectory, "cache");

    public static string StateFilePath => Path.Combine(DataDirectory, "state.json");

    public static string ApiKeyFilePath => Path.Combine(DataDirectory, "apikey.bin");

    private static string ResolveDataDirectory()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), FolderName),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), FolderName),
            Path.Combine(AppContext.BaseDirectory, "data"),
            Path.Combine(Path.GetTempPath(), FolderName),
        };

        foreach (var candidate in candidates)
        {
            if (TryPrepare(candidate, out var error))
            {
                StartupLog.Write($"数据目录：{candidate}");
                return candidate;
            }

            StartupLog.Write($"[warn] 数据目录不可用：{candidate} —— {error}");
        }

        StartupLog.Write("[warn] 所有候选数据目录都不可写，相关功能将降级");
        return candidates[0];
    }

    /// <summary>能否在 <paramref name="directory"/> 里真正写入。</summary>
    private static bool TryPrepare(string directory, out string error)
    {
        error = string.Empty;
        try
        {
            Directory.CreateDirectory(directory);
        }
        catch (Exception ex)
        {
            error = "创建目录失败 " + ex.GetType().Name + ": " + ex.Message;
            return false;
        }

        // 用随机文件名：避免和任何历史残留、或别的进程占用的名字撞上
        var probe = Path.Combine(directory, ".write-probe-" + Path.GetRandomFileName());
        try
        {
            // 目录存在但不可写是最常见的情况，必须实际写一次才知道
            File.WriteAllText(probe, "1");
        }
        catch (Exception ex)
        {
            error = "写入失败 " + ex.GetType().Name + ": " + ex.Message;
            return false;
        }

        // 清理失败**不算**目录不可用。实测在 Windows 上刚写完的文件偶尔删不掉
        // （杀毒扫描、搜索索引器短暂持有句柄），把它当成不可用会误判掉一个好目录。
        try
        {
            File.Delete(probe);
        }
        catch (Exception ex)
        {
            StartupLog.Write($"[warn] 探测文件清理失败（不影响判定）：{probe} —— {ex.GetType().Name}");
        }

        return true;
    }
}
