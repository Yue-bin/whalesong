using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using WhaleSong.Diagnostics;

namespace WhaleSong.Security;

/// <summary>
/// API Key 的本地存储。
///
/// 默认路径：<see cref="AppPaths.ApiKeyFilePath"/>，内容是 DPAPI 加密后的密文
/// （<see cref="DataProtectionScope.CurrentUser"/> —— 只有本机本账户能解开，明文不落盘）。
///
/// 另外支持 <c>DEEPSEEK_API_KEY</c> 环境变量覆盖，用途有两个：
///   1. 开发/调试时不想反复写文件
///   2. CI 里跑集成测试
/// 环境变量优先于文件。
///
/// 写入策略是**多候选 + 逐级降级**，因为实测遇到过「目录 ACL 正常、进程也正常，
/// 但写临时文件仍然被拒」的情况，光靠单一路径无法自愈：
///   1. 首选路径，先写唯一名临时文件再原子替换
///   2. 临时文件写不进去时，直接写目标文件
///   3. 首选路径整体失败时，退到 exe 同目录
/// 全部失败才抛异常，且异常里带上每条路径的具体原因，便于用户自助排查。
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ApiKeyStore
{
    /// <summary>环境变量名。设置后优先于本地加密文件。</summary>
    public const string EnvironmentVariableName = "DEEPSEEK_API_KEY";

    // 附加熵：让别的程序即使拿到同一个密文文件，也不能直接 Unprotect 出来
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("WhaleSong.ApiKey.v1");

    private readonly List<string> _candidatePaths;

    /// <param name="filePath">首选路径。省略则用 <see cref="AppPaths.ApiKeyFilePath"/>。</param>
    /// <param name="fallbackFilePath">兜底路径。省略则用 exe 同目录的 apikey.bin。</param>
    public ApiKeyStore(string? filePath = null, string? fallbackFilePath = null)
    {
        var primary = filePath ?? AppPaths.ApiKeyFilePath;
        var fallback = fallbackFilePath ?? Path.Combine(AppContext.BaseDirectory, "apikey.bin");

        _candidatePaths = [primary];
        if (!string.Equals(primary, fallback, StringComparison.OrdinalIgnoreCase))
        {
            _candidatePaths.Add(fallback);
        }
    }

    /// <summary>首选路径（用于界面显示）。</summary>
    public string FilePath => _candidatePaths[0];

    /// <summary>所有会被尝试的路径，按优先级排列。</summary>
    public IReadOnlyList<string> CandidatePaths => _candidatePaths;

    /// <summary>取当前可用的 Key。环境变量优先；文件按候选顺序找第一个能解开的。</summary>
    public string? Load()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable(EnvironmentVariableName);
        if (!string.IsNullOrWhiteSpace(fromEnvironment)) return fromEnvironment.Trim();

        foreach (var path in _candidatePaths)
        {
            if (!File.Exists(path)) continue;

            try
            {
                var cipher = File.ReadAllBytes(path);
                var plain = ProtectedData.Unprotect(cipher, Entropy, DataProtectionScope.CurrentUser);
                var key = Encoding.UTF8.GetString(plain).Trim();
                if (!string.IsNullOrWhiteSpace(key)) return key;
            }
            catch (Exception ex)
            {
                // 常见原因：文件被别的账户/机器加密过、文件损坏
                StartupLog.Write($"[warn] 读取 API Key 失败：{path}", ex);
            }
        }

        return null;
    }

    /// <summary>加密并写入。按候选路径逐级降级，全部失败才抛。</summary>
    /// <exception cref="IOException">所有候选路径都写不进去。</exception>
    public void Save(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new ArgumentException("API Key 不能为空", nameof(apiKey));

        var plain = Encoding.UTF8.GetBytes(apiKey.Trim());
        var cipher = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);

        var failures = new List<string>();

        foreach (var path in _candidatePaths)
        {
            if (TryWrite(path, cipher, out var error))
            {
                StartupLog.Write($"API Key 已加密保存到 {path}");
                return;
            }

            failures.Add($"{path} —— {error}");
        }

        var detail = string.Join(Environment.NewLine, failures.Select(f => "  · " + f));
        StartupLog.Write($"[warn] 保存 API Key 失败：{detail}");

        throw new IOException(
            "无法保存 API Key，所有候选位置都写不进去：" + Environment.NewLine + detail
            + Environment.NewLine
            + $"可以用环境变量 {EnvironmentVariableName} 临时提供 Key。");
    }

    /// <summary>删除所有候选路径上的 Key 文件。</summary>
    public void Clear()
    {
        foreach (var path in _candidatePaths)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception ex)
            {
                StartupLog.Write($"[warn] 删除 API Key 失败：{path}", ex);
            }
        }

        StartupLog.Write("API Key 已删除");
    }

    /// <summary>是否已配置（环境变量或任一文件来源）。</summary>
    public bool HasKey => Load() is not null;

    private static bool TryWrite(string path, byte[] cipher, out string error)
    {
        error = string.Empty;

        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            // 临时文件用唯一名字：避免上一次失败留下的同名文件（可能是只读或目录）把这次也挡住
            var temp = path + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";

            try
            {
                File.WriteAllBytes(temp, cipher);
                File.Move(temp, path, overwrite: true);
                return true;
            }
            catch (Exception tempEx)
            {
                // 临时文件这条路走不通时，直接写目标文件
                try { if (File.Exists(temp)) File.Delete(temp); } catch { /* 删不掉就算了 */ }

                try
                {
                    File.WriteAllBytes(path, cipher);
                    return true;
                }
                catch (Exception directEx)
                {
                    error = $"{tempEx.GetType().Name}（临时文件）/ {directEx.GetType().Name}: {directEx.Message}";
                    return false;
                }
            }
        }
        catch (Exception ex)
        {
            error = ex.GetType().Name + ": " + ex.Message;
            return false;
        }
    }
}
