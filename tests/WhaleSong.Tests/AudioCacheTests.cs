using System;
using System.IO;
using System.Threading;
using WhaleSong.Cache;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>
/// 磁盘缓存的行为：存取、容量统计、LRU 淘汰、跨实例持久化、索引损坏的恢复。
/// </summary>
public sealed class AudioCacheTests : IDisposable
{
    private readonly string _dir;

    public AudioCacheTests()
    {
        _dir = TestPaths.CreateTempDirectory("cache");
    }

    public void Dispose()
    {
        TestPaths.TryDelete(_dir);
    }

    private static byte[] Pcm(int bytes = 200)
    {
        var data = new byte[bytes];
        for (var i = 0; i < bytes; i++) data[i] = (byte)(i % 251);
        return data;
    }

    [Fact]
    public void Put_ThenTryGet_ReturnsSameBytes()
    {
        var cache = new AudioCache(_dir);
        var pcm = Pcm();

        cache.Put("key1", pcm, "你好", "stella", 4);

        Assert.True(cache.TryGet("key1", out var read));
        Assert.Equal(pcm, read);
    }

    [Fact]
    public void TryGet_MissingKey_ReturnsFalse()
    {
        var cache = new AudioCache(_dir);

        Assert.False(cache.TryGet("nope", out var read));
        Assert.Empty(read);
    }

    [Fact]
    public void TotalBytes_TracksWrites()
    {
        var cache = new AudioCache(_dir);

        cache.Put("a", Pcm(100), "a", "stella", 2);
        cache.Put("b", Pcm(250), "b", "stella", 2);

        Assert.Equal(350, cache.TotalBytes);
        Assert.Equal(2, cache.Count);
    }

    [Fact]
    public void Put_SameKeyTwice_DoesNotDoubleCountBytes()
    {
        var cache = new AudioCache(_dir);

        cache.Put("a", Pcm(100), "a", "stella", 2);
        cache.Put("a", Pcm(100), "a", "stella", 2);

        Assert.Equal(100, cache.TotalBytes);
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void Entries_SurviveAcrossInstances()
    {
        var first = new AudioCache(_dir);
        first.Put("persisted", Pcm(), "持久化检查", "tide", 10);

        var second = new AudioCache(_dir);

        Assert.Equal(1, second.Count);
        Assert.True(second.TryGet("persisted", out var read));
        Assert.Equal(Pcm(), read);
    }

    [Fact]
    public void Evict_RemovesLeastRecentlyUsedFirst()
    {
        // 上限刚好装 3 条 100 字节的数据
        var cache = new AudioCache(_dir, maxBytes: 300);

        cache.Put("oldest", Pcm(100), "oldest", "stella", 2);
        Thread.Sleep(20);
        cache.Put("middle", Pcm(100), "middle", "stella", 2);
        Thread.Sleep(20);
        cache.Put("newest", Pcm(100), "newest", "stella", 2);
        Thread.Sleep(20);

        // 摸一下 oldest，让它变成最近使用，这样被淘汰的应当是 middle
        Assert.True(cache.TryGet("oldest", out _));
        Thread.Sleep(20);

        cache.Put("extra", Pcm(100), "extra", "stella", 2);

        Assert.True(cache.TotalBytes <= 300, $"淘汰后仍超上限：{cache.TotalBytes}");
        Assert.False(cache.TryGet("middle", out _), "按 LRU，最久未用的 middle 应当被淘汰");
        Assert.True(cache.TryGet("oldest", out _), "刚被访问过的 oldest 不该被淘汰");
        Assert.True(cache.TryGet("extra", out _), "刚写入的 extra 必须还在");
    }

    [Fact]
    public void EvictToFit_ReturnsNumberOfRemovedEntries()
    {
        var cache = new AudioCache(_dir, maxBytes: 100);
        cache.Put("a", Pcm(100), "a", "stella", 2);
        cache.Put("b", Pcm(100), "b", "stella", 2); // 写入时已自动淘汰，这里总量应已回到 100

        Assert.True(cache.TotalBytes <= 100);
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void CorruptIndex_DoesNotThrow_AndAdoptsExistingAudio()
    {
        // 造一个损坏的索引 + 一个真实存在的音频文件
        File.WriteAllText(Path.Combine(_dir, "index.json"), "{ 这不是合法 JSON ");
        File.WriteAllBytes(Path.Combine(_dir, "abc123.pcm"), Pcm(64));

        var cache = new AudioCache(_dir);

        Assert.Equal(1, cache.Count);
        Assert.True(cache.TryGet("abc123", out var read));
        Assert.Equal(64, read.Length);
    }

    [Fact]
    public void TryGet_WhenFileWasDeletedExternally_MissesAndDropsEntry()
    {
        var cache = new AudioCache(_dir);
        cache.Put("gone", Pcm(), "x", "stella", 2);

        File.Delete(Path.Combine(_dir, "gone.pcm"));

        Assert.False(cache.TryGet("gone", out _));
        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public void Clear_RemovesEntriesAndIndex()
    {
        var cache = new AudioCache(_dir);
        cache.Put("a", Pcm(), "a", "stella", 2);
        cache.Put("b", Pcm(), "b", "stella", 2);

        cache.Clear();

        Assert.Equal(0, cache.Count);
        Assert.Equal(0, cache.TotalBytes);
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public void Snapshot_ReturnsMostRecentlyUsedFirst()
    {
        var cache = new AudioCache(_dir);
        cache.Put("a", Pcm(), "a", "stella", 2);
        Thread.Sleep(20);
        cache.Put("b", Pcm(), "b", "stella", 2);

        var snapshot = cache.Snapshot();

        Assert.Equal(2, snapshot.Count);
        Assert.Equal("b", snapshot[0].Key);
    }

    [Fact]
    public void Put_RejectsEmptyKey()
    {
        var cache = new AudioCache(_dir);

        Assert.ThrowsAny<ArgumentException>(() => cache.Put(string.Empty, Pcm(), "x", "stella", 2));
    }

    /// <summary>
    /// 目录不可用时（用文件占住路径来模拟）必须降级为「禁用缓存」，
    /// 而不是抛异常 —— 缓存是加速手段，不该把播报打断。
    /// </summary>
    [Fact]
    public void UnusableDirectory_DegradesToDisabled_WithoutThrowing()
    {
        var blocker = Path.Combine(_dir, "blocked-as-dir");
        File.WriteAllText(blocker, "我用一个文件占住了目录路径");

        var cache = new AudioCache(blocker);

        Assert.False(cache.IsAvailable);
        cache.Put("k", Pcm(), "x", "stella", 2); // 不该抛
        Assert.False(cache.TryGet("k", out _));
        Assert.Equal(0, cache.Count);
    }
}
