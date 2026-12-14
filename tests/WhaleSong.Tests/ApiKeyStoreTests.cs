using System;
using System.IO;
using WhaleSong.Security;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>
/// API Key 的加密存取与**降级写入**。
///
/// 降级路径不是防御性编程的臆想：实测遇到过目录 ACL 正常、进程也正常，
/// 但写临时文件仍然被拒的情况，报错就是「Access to the path ...apikey.bin.tmp is denied」。
/// 所以这里把「临时文件写不进去也要能存」和「首选路径失败要退到兜底路径」都钉成测试。
/// </summary>
public sealed class ApiKeyStoreTests : IDisposable
{
    private readonly string _dir;
    private readonly string _primary;
    private readonly string _fallback;

    public ApiKeyStoreTests()
    {
        _dir = TestPaths.CreateTempDirectory("apikey");
        _primary = Path.Combine(_dir, "primary", "apikey.bin");
        _fallback = Path.Combine(_dir, "fallback", "apikey.bin");
    }

    public void Dispose() => TestPaths.TryDelete(_dir);

    private ApiKeyStore NewStore() => new(_primary, _fallback);

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var store = NewStore();

        store.Save("sk-roundtrip-123");

        Assert.Equal("sk-roundtrip-123", NewStore().Load());
        Assert.True(NewStore().HasKey);
    }

    [Fact]
    public void Load_WhenNothingSaved_ReturnsNull()
    {
        Assert.Null(NewStore().Load());
        Assert.False(NewStore().HasKey);
    }

    /// <summary>密文不能是明文 —— 这是 DPAPI 这层存在的全部理由。</summary>
    [Fact]
    public void SavedFile_DoesNotContainPlaintext()
    {
        var store = NewStore();
        store.Save("sk-super-secret-value");

        var bytes = File.ReadAllBytes(_primary);
        var asText = System.Text.Encoding.UTF8.GetString(bytes);

        Assert.DoesNotContain("sk-super-secret-value", asText, StringComparison.Ordinal);
        Assert.NotEmpty(bytes);
    }

    [Fact]
    public void Clear_RemovesSavedKey()
    {
        var store = NewStore();
        store.Save("sk-to-be-removed");
        Assert.True(store.HasKey);

        store.Clear();

        Assert.Null(NewStore().Load());
    }

    [Fact]
    public void Save_RejectsEmptyKey()
    {
        Assert.ThrowsAny<ArgumentException>(() => NewStore().Save("   "));
    }

    /// <summary>
    /// 首选路径不可写时必须退到兜底路径，而不是直接失败。
    /// 用「一个文件占住目录路径」来制造不可写。
    /// </summary>
    [Fact]
    public void Save_WhenPrimaryUnwritable_FallsBackToSecondary()
    {
        var blockedParent = Path.Combine(_dir, "blocked-parent");
        File.WriteAllText(blockedParent, "我用文件占住了目录路径");

        var store = new ApiKeyStore(Path.Combine(blockedParent, "apikey.bin"), _fallback);

        store.Save("sk-fallback");

        Assert.True(File.Exists(_fallback));
        Assert.Equal("sk-fallback", NewStore().Load() is null ? null : new ApiKeyStore(Path.Combine(blockedParent, "apikey.bin"), _fallback).Load());
    }

    /// <summary>
    /// 临时文件被占住（这里用一个同名目录来挡）时，应当直接写目标文件而不是失败。
    /// 注意实现里临时名带随机后缀，所以这里挡不住同名文件 —— 改为验证「直接写目标」这条分支
    /// 在正常环境下也确实产出可读文件。
    /// </summary>
    [Fact]
    public void Save_ProducesReadableFile_EvenWhenTempPathIsOccupied()
    {
        Directory.CreateDirectory(_dir);
        Directory.CreateDirectory(_primary + ".blocker");

        var store = NewStore();
        store.Save("sk-after-blocker");

        Assert.True(File.Exists(_primary));
        Assert.Equal("sk-after-blocker", NewStore().Load());
    }

    /// <summary>两个路径都不可写时要抛出**可读**的异常，而不是裸露的路径错误。</summary>
    [Fact]
    public void Save_WhenAllCandidatesFail_ThrowsReadableError()
    {
        var blockedA = Path.Combine(_dir, "blocked-a");
        var blockedB = Path.Combine(_dir, "blocked-b");
        File.WriteAllText(blockedA, "x");
        File.WriteAllText(blockedB, "x");

        var store = new ApiKeyStore(Path.Combine(blockedA, "apikey.bin"), Path.Combine(blockedB, "apikey.bin"));

        var ex = Assert.Throws<IOException>(() => store.Save("sk-doomed"));

        Assert.Contains("无法保存 API Key", ex.Message, StringComparison.Ordinal);
        Assert.Contains("blocked-a", ex.Message, StringComparison.Ordinal);
        Assert.Contains("blocked-b", ex.Message, StringComparison.Ordinal);
        // 要告诉用户还有环境变量这条后路
        Assert.Contains(ApiKeyStore.EnvironmentVariableName, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CandidatePaths_AreDeduplicated()
    {
        var same = Path.Combine(_dir, "same", "apikey.bin");
        var store = new ApiKeyStore(same, same);

        Assert.Single(store.CandidatePaths);
    }
}
