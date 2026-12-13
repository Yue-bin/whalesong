using System;
using System.IO;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using WhaleSong.Diagnostics;

namespace WhaleSong.Security;

/// <summary>
/// API Key 的本地存储。
///
/// 默认路径：<c>%LOCALAPPDATA%\WhaleSong\apikey.bin</c>，内容是 DPAPI 加密后的密文
/// （<see cref="DataProtectionScope.CurrentUser"/> —— 只有本机本账户能解开，明文不落盘）。
///
/// 另外支持 <c>DEEPSEEK_API_KEY</c> 环境变量覆盖，用途有两个：
///   1. 开发/调试时不想反复写文件
///   2. CI 里跑集成测试
/// 环境变量优先于文件；这是有意的——临时替换比临时改文件方便。
///
/// 注意：DPAPI 密文不可跨机器、跨重装迁移。换机器要重新填。
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ApiKeyStore
{
    /// <summary>环境变量名。设置后优先于本地加密文件。</summary>
    public const string EnvironmentVariableName = "DEEPSEEK_API_KEY";

    // 附加熵：让别的程序即使拿到同一个密文文件，也不能直接 Unprotect 出来
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("WhaleSong.ApiKey.v1");

    private readonly string _filePath;

    public ApiKeyStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WhaleSong",
            "apikey.bin");
    }

    public string FilePath => _filePath;

    /// <summary>取当前可用的 Key。文件不存在且没有环境变量时返回 null。</summary>
    public string? Load()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable(EnvironmentVariableName);
        if (!string.IsNullOrWhiteSpace(fromEnvironment)) return fromEnvironment.Trim();

        if (!File.Exists(_filePath)) return null;

        try
        {
            var cipher = File.ReadAllBytes(_filePath);
            var plain = ProtectedData.Unprotect(cipher, Entropy, DataProtectionScope.CurrentUser);
            var key = Encoding.UTF8.GetString(plain).Trim();
            return string.IsNullOrWhiteSpace(key) ? null : key;
        }
        catch (Exception ex)
        {
            // 常见原因：文件被别的账户/机器加密过、文件损坏
            StartupLog.Write("[warn] 读取 API Key 失败", ex);
            return null;
        }
    }

    /// <summary>加密并写入。会覆盖已有内容。</summary>
    public void Save(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new ArgumentException("API Key 不能为空", nameof(apiKey));

        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        var plain = Encoding.UTF8.GetBytes(apiKey.Trim());
        var cipher = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);

        // 先写临时文件再替换，避免写到一半断电留下半个密文
        var temp = _filePath + ".tmp";
        File.WriteAllBytes(temp, cipher);
        File.Move(temp, _filePath, overwrite: true);

        StartupLog.Write($"API Key 已加密保存到 {_filePath}");
    }

    public void Clear()
    {
        if (!File.Exists(_filePath)) return;
        File.Delete(_filePath);
        StartupLog.Write("API Key 已删除");
    }

    /// <summary>是否已配置（环境变量或文件任一来源）。</summary>
    public bool HasKey => Load() is not null;
}
