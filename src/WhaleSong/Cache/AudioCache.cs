using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using WhaleSong.Diagnostics;

namespace WhaleSong.Cache;

/// <summary>
/// 磁盘上的音频缓存：一条一个 <c>.pcm</c>（裸 PCM，无文件头）+ 一个 <c>index.json</c>。
///
/// 为什么是「一条一个文件」而不是单文件加索引：透明、可手动排查、可单删。
/// 代价是文件数多，但几条到几百条的量级完全无所谓。
///
/// 淘汰策略：容量上限（默认 200 MB）+ LRU（按 <see cref="CacheEntry.LastAccessUtc"/>）。
/// 注意：**置顶功能不参与淘汰** —— 也就是说缓存层完全不知道「置顶」这个概念存在，
/// 两者解耦。
/// </summary>
public sealed class AudioCache
{
    /// <summary>默认容量上限 200 MB。</summary>
    public const long DefaultMaxBytes = 200L * 1024 * 1024;

    private const string IndexFileName = "index.json";
    private const string AudioExtension = ".pcm";

    private readonly object _gate = new();
    private readonly string _directory;
    private readonly string _indexPath;
    private readonly long _maxBytes;
    private readonly Dictionary<string, CacheEntry> _entries = new(StringComparer.Ordinal);

    private long _totalBytes;
    private bool _available = true;

    public AudioCache(string directory, long maxBytes = DefaultMaxBytes)
    {
        _directory = directory;
        _indexPath = Path.Combine(directory, IndexFileName);
        _maxBytes = maxBytes;

        lock (_gate)
        {
            Load();
        }
    }

    /// <summary>
    /// 默认位置：<c>%LOCALAPPDATA%\WhaleSong\cache</c>。
    /// 用 LocalApplicationData 而不是漫游目录：音频缓存没必要跟着账户漫游。
    /// </summary>
    public static AudioCache CreateDefault()
        => new(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WhaleSong",
            "cache"));

    public string Directory => _directory;

    /// <summary>
    /// 缓存是否可用。目录不可写时（只读配置目录、磁盘满、组策略重定向、权限受限）
    /// 会降级为「不可用」：<see cref="TryGet"/> 永远未命中、<see cref="Put"/> 静默跳过。
    ///
    /// 这是有意的：缓存是加速手段，它的失败绝不该把播报打断。
    /// </summary>
    public bool IsAvailable
    {
        get { lock (_gate) return _available; }
    }

    public long MaxBytes => _maxBytes;

    public long TotalBytes
    {
        get { lock (_gate) return _totalBytes; }
    }

    public int Count
    {
        get { lock (_gate) return _entries.Count; }
    }

    /// <summary>当前所有条目的快照，供界面上显示占用。</summary>
    public IReadOnlyList<CacheEntry> Snapshot()
    {
        lock (_gate)
        {
            return _entries.Values
                .Select(Copy)
                .OrderByDescending(e => e.LastAccessUtc)
                .ToList();
        }
    }

    /// <summary>
    /// 取一条缓存。命中时会更新最近访问时间（LRU 依据）并落盘索引。
    /// </summary>
    public bool TryGet(string key, out byte[] pcm)
    {
        pcm = [];

        lock (_gate)
        {
            if (!_available) return false;
            if (!_entries.TryGetValue(key, out var entry)) return false;

            var path = Path.Combine(_directory, entry.FileName);
            try
            {
                if (!File.Exists(path))
                {
                    // 索引说有、磁盘上没了：当成未命中，顺手清掉这条脏索引
                    StartupLog.Write($"[warn] 缓存索引指向的文件缺失，已移除该条: {entry.FileName}");
                    _entries.Remove(key);
                    _totalBytes -= entry.Bytes;
                    SaveIndex();
                    return false;
                }

                pcm = File.ReadAllBytes(path);
                entry.LastAccessUtc = DateTimeOffset.UtcNow;
                SaveIndex();
                return true;
            }
            catch (Exception ex)
            {
                StartupLog.Write("[warn] 读取缓存失败", ex);
                return false;
            }
        }
    }

    /// <summary>写入一条缓存，必要时按 LRU 淘汰到容量上限以内。</summary>
    public void Put(string key, byte[] pcm, string text, string voiceId, int billingChars)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(pcm);

        lock (_gate)
        {
            if (!_available) return;

            try
            {
                WriteEntry(key, pcm, text, voiceId, billingChars);
            }
            catch (Exception ex)
            {
                // 写失败（磁盘满、权限变化、路径被占用）只影响加速，不该影响播报
                _available = false;
                StartupLog.Write("[warn] 写入缓存失败，本次运行后续将不再使用缓存", ex);
            }
        }
    }

    private void WriteEntry(string key, byte[] pcm, string text, string voiceId, int billingChars)
    {
        System.IO.Directory.CreateDirectory(_directory);

        var fileName = key + AudioExtension;
        var path = Path.Combine(_directory, fileName);
        File.WriteAllBytes(path, pcm);

        if (_entries.TryGetValue(key, out var existing))
        {
            // 同键重写：先扣掉旧的占用，避免重复计数
            _totalBytes -= existing.Bytes;
        }

        var now = DateTimeOffset.UtcNow;
        _entries[key] = new CacheEntry
        {
            Key = key,
            FileName = fileName,
            Text = text,
            VoiceId = voiceId,
            BillingChars = billingChars,
            Bytes = pcm.Length,
            CreatedUtc = existing?.CreatedUtc ?? now,
            LastAccessUtc = now,
        };
        _totalBytes += pcm.Length;

        EvictToFitCore();
        SaveIndex();
    }

    /// <summary>清空缓存（含索引）。主要给测试与将来的「清空缓存」按钮用。</summary>
    public void Clear()
    {
        lock (_gate)
        {
            foreach (var entry in _entries.Values.ToList())
            {
                TryDeleteFile(entry.FileName);
            }

            _entries.Clear();
            _totalBytes = 0;
            TryDeleteFile(IndexFileName);
        }
    }

    /// <summary>按 LRU 淘汰直到总量不超上限。返回被淘汰的条数。</summary>
    public int EvictToFit()
    {
        lock (_gate)
        {
            return EvictToFitCore();
        }
    }

    // ---------------- 内部实现 ----------------

    private int EvictToFitCore()
    {
        if (_totalBytes <= _maxBytes) return 0;

        var removed = 0;

        // 按最近访问时间升序 = 最久未用的排在前面
        foreach (var entry in _entries.Values.OrderBy(e => e.LastAccessUtc).ToList())
        {
            if (_totalBytes <= _maxBytes) break;

            TryDeleteFile(entry.FileName);
            _entries.Remove(entry.Key);
            _totalBytes -= entry.Bytes;
            removed++;
        }

        if (removed > 0)
        {
            StartupLog.Write($"缓存超出上限，已按 LRU 淘汰 {removed} 条，当前 {_totalBytes / 1024 / 1024.0:F1} MB");
        }

        return removed;
    }

    private void TryDeleteFile(string fileName)
    {
        try
        {
            var path = Path.Combine(_directory, fileName);
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex)
        {
            StartupLog.Write($"[warn] 删除缓存文件失败: {fileName}", ex);
        }
    }

    private void Load()
    {
        try
        {
            System.IO.Directory.CreateDirectory(_directory);

            // 光「能创建」不算数：目录可能已存在但不可写，所以探测一次真实写入能力
            var probe = Path.Combine(_directory, ".write-probe");
            File.WriteAllText(probe, "1");
            File.Delete(probe);
        }
        catch (Exception ex)
        {
            _available = false;
            StartupLog.Write($"[warn] 缓存目录不可用，本次运行将不使用缓存：{_directory}", ex);
            return;
        }

        var loadedAny = false;

        if (File.Exists(_indexPath))
        {
            try
            {
                var json = File.ReadAllText(_indexPath);
                var list = JsonSerializer.Deserialize(json, CacheJsonContext.Default.ListCacheEntry);

                if (list is not null)
                {
                    foreach (var entry in list)
                    {
                        if (string.IsNullOrEmpty(entry.Key) || string.IsNullOrEmpty(entry.FileName)) continue;

                        var path = Path.Combine(_directory, entry.FileName);
                        if (!File.Exists(path)) continue; // 文件已不在，跳过

                        _entries[entry.Key] = entry;
                        _totalBytes += entry.Bytes;
                        loadedAny = true;
                    }
                }
            }
            catch (Exception ex)
            {
                // 索引损坏不该让程序起不来，也不该把已有音频一起废掉 —— 走下面的收养逻辑
                StartupLog.Write("[warn] 缓存索引损坏，将尝试从磁盘文件重建索引", ex);
            }
        }

        if (!loadedAny)
        {
            AdoptOrphanFiles();
        }
    }

    /// <summary>
    /// 把目录里存在但索引里没有的 <c>.pcm</c> 收养进来。
    /// 用文件名当键、用文件时间当时间戳 —— 音频本身是好的，索引丢了不该连它一起丢。
    /// </summary>
    private void AdoptOrphanFiles()
    {
        try
        {
            foreach (var path in System.IO.Directory.EnumerateFiles(_directory, "*" + AudioExtension))
            {
                var fileName = Path.GetFileName(path);
                var key = Path.GetFileNameWithoutExtension(fileName);
                if (string.IsNullOrEmpty(key) || _entries.ContainsKey(key)) continue;

                var info = new FileInfo(path);
                _entries[key] = new CacheEntry
                {
                    Key = key,
                    FileName = fileName,
                    Text = string.Empty,
                    VoiceId = string.Empty,
                    BillingChars = 0,
                    Bytes = info.Length,
                    CreatedUtc = info.CreationTimeUtc,
                    LastAccessUtc = info.LastWriteTimeUtc,
                };
                _totalBytes += info.Length;
            }

            if (_entries.Count > 0)
            {
                StartupLog.Write($"缓存索引已从磁盘重建，收养 {_entries.Count} 条");
                EvictToFitCore();
                SaveIndex();
            }
        }
        catch (Exception ex)
        {
            StartupLog.Write("[warn] 重建缓存索引失败", ex);
        }
    }

    /// <summary>原子写索引：先写临时文件再替换，避免写到一半断电留下半个 JSON。</summary>
    private void SaveIndex()
    {
        try
        {
            System.IO.Directory.CreateDirectory(_directory);

            var list = _entries.Values.OrderByDescending(e => e.LastAccessUtc).ToList();
            var json = JsonSerializer.Serialize(list, CacheJsonContext.Default.ListCacheEntry);

            var temp = _indexPath + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, _indexPath, overwrite: true);
        }
        catch (Exception ex)
        {
            StartupLog.Write("[warn] 写入缓存索引失败", ex);
        }
    }

    private static CacheEntry Copy(CacheEntry e) => new()
    {
        Key = e.Key,
        FileName = e.FileName,
        Text = e.Text,
        VoiceId = e.VoiceId,
        BillingChars = e.BillingChars,
        Bytes = e.Bytes,
        CreatedUtc = e.CreatedUtc,
        LastAccessUtc = e.LastAccessUtc,
    };
}
