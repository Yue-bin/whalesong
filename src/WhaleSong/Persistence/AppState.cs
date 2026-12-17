using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace WhaleSong.Persistence;

/// <summary>一条历史记录（持久化形态）。</summary>
public sealed class HistoryRecord
{
    /// <summary>显示用的「HH:mm:ss」。</summary>
    public string Time { get; set; } = string.Empty;

    public DateTimeOffset TimestampUtc { get; set; }

    /// <summary>原文（已按显示长度裁剪过）。</summary>
    public string Text { get; set; } = string.Empty;

    public string VoiceId { get; set; } = string.Empty;

    public string VoiceDisplayName { get; set; } = string.Empty;

    public int BillingChars { get; set; }

    public decimal CostYuan { get; set; }

    public bool CacheHit { get; set; }

    public bool Cancelled { get; set; }
}

/// <summary>
/// 一条置顶（持久化形态）。
///
/// 置顶的粒度是「文本 + 当时的音色」：同一句话用两个音色说，可以各置一条。
/// 这样点一下置顶就必然对应一条确定的缓存 key，不会出现「点了却要重新花钱」的意外。
/// </summary>
public sealed class PinRecord
{
    /// <summary>**原文**（未裁剪），重放时要用它去算缓存键。</summary>
    public string Text { get; set; } = string.Empty;

    public string VoiceId { get; set; } = string.Empty;

    public string VoiceDisplayName { get; set; } = string.Empty;

    public int BillingChars { get; set; }

    /// <summary>置顶时间，排序依据（最近置顶的在前）。</summary>
    public DateTimeOffset PinnedUtc { get; set; }
}

/// <summary>落盘的完整应用状态。</summary>
public sealed class AppState
{
    public List<HistoryRecord> History { get; set; } = [];

    public List<PinRecord> Pins { get; set; } = [];

    /// <summary>true = 按折扣价 1.5 元/万字；false = 按刊例价 3.0 元/万字。</summary>
    public bool UseDiscountedPrice { get; set; } = true;

    public string DefaultVoiceId { get; set; } = "stella";

    /// <summary>首次运行引导是否已经走过一次（只自动弹一次设置窗）。</summary>
    public bool HasCompletedFirstRun { get; set; }

    /// <summary>主窗口宽度（用户可拉伸，跨重启保留）。</summary>
    public double WindowWidth { get; set; } = 820;
}

/// <summary>
/// 状态文件的 JSON 上下文（源生成）。
/// 用源生成而不是反射式序列化，是为了将来做 AOT/裁剪时不需要额外补根描述符。
/// </summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AppState))]
internal sealed partial class AppStateJsonContext : JsonSerializerContext
{
}
