using System;
using System.Text;

namespace WhaleSong.Tts;

/// <summary>
/// DeepSeek TTS 费用估算。规则全部来自官方文档（api-docs.deepseek.com/zh-cn/guides/tts）：
///
///   · 计费单位：每 10,000 计费字符
///   · 刊例价 3 元；限时折扣价 1.5 元（5 折）
///   · **汉字算 2 个字符**，英文字母、数字、空格等其他字符算 1 个
///   · 单次请求上限 10,000 计费字符
///
/// ⚠️ 已知的不确定性（写在这里免得后人以为是精确值）：
/// 服务端有 <c>filter_markdown</c> 参数且默认 true，会在朗读前去掉 Markdown。
/// 官方没有说明计费发生在过滤之前还是之后，所以这里按「过滤前的原文」估算，
/// 结果会**系统性偏高**，但不会低估。
/// </summary>
public static class BillingEstimator
{
    public const decimal ListYuanPerTenThousandChars = 3.0m;
    public const decimal DiscountedYuanPerTenThousandChars = 1.5m;

    /// <summary>单次请求的计费字符上限（官方硬限制）。</summary>
    public const int MaxBillingCharsPerRequest = 10_000;

    /// <summary>按官方规则折算成「计费字符数」。汉字算 2，其余算 1。</summary>
    public static int CountBillingChars(string? text)
    {
        if (string.IsNullOrEmpty(text)) return 0;

        var total = 0;
        foreach (var rune in text.AsSpan().EnumerateRunes())
        {
            total += IsHan(rune) ? 2 : 1;
        }

        return total;
    }

    public static decimal EstimateYuan(int billingChars, decimal yuanPerTenThousandChars)
        => billingChars / 10_000m * yuanPerTenThousandChars;

    /// <summary>
    /// 汉字（含扩展区）判定。
    /// 注意：中文标点（，。！）**不**算汉字，按官方规则计 1 个字符。
    /// </summary>
    private static bool IsHan(Rune rune)
    {
        var v = rune.Value;
        return v is (>= 0x4E00 and <= 0x9FFF)      // CJK 统一表意文字
            or (>= 0x3400 and <= 0x4DBF)          // 扩展 A
            or (>= 0xF900 and <= 0xFAFF)          // 兼容表意文字
            or (>= 0x20000 and <= 0x2A6DF)        // 扩展 B
            or (>= 0x2A700 and <= 0x2EBEF)        // 扩展 C-F
            or (>= 0x30000 and <= 0x323AF);       // 扩展 G-H
    }
}
