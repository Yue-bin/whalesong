using System;

namespace WhaleSong.Cache;

/// <summary>缓存索引里的一条记录。序列化后存进 <c>index.json</c>。</summary>
public sealed class CacheEntry
{
    /// <summary>缓存键，也是文件名的主干。</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>音频文件名（相对缓存目录）。</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>规范化后的原文，只用于排障时人工辨认，不参与查键。</summary>
    public string Text { get; set; } = string.Empty;

    public string VoiceId { get; set; } = string.Empty;

    /// <summary>该条对应的计费字符数，用于算「缓存省下多少钱」。</summary>
    public int BillingChars { get; set; }

    /// <summary>音频字节数，用于容量统计。</summary>
    public long Bytes { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    /// <summary>最近一次被读取的时间，LRU 淘汰的依据。</summary>
    public DateTimeOffset LastAccessUtc { get; set; }
}
