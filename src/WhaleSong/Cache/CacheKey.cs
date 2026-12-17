using System;
using System.Security.Cryptography;
using System.Text;

namespace WhaleSong.Cache;

/// <summary>
/// 缓存键的计算与文本规范化。
///
/// 键必须包含 <c>(规范化文本, voiceId, producer, format, filterMarkdown)</c> ——
/// 任何一项不同，产出的字节就可能不同，不能复用。
///
/// 特别说明 <c>filterMarkdown</c> 为什么必须在键里：它是**服务端**执行的
/// 「朗读前去掉 Markdown」。同一段原文在它为 true/false 时读出来是两个东西，
/// 若排除在键外就会串味。
///
/// 特别说明 <c>producer</c>（合成器身份）为什么必须在键里：同一段文本，
/// 本地占位音产的是嘀嘀嘀、真实接口产的是朗读，两者绝不能互相命中。
/// 实测踩过：没配 Key 时把占位音写进了缓存，配好 Key 之后说同一句放出来还是占位音。
///
/// 规范化只做「去首尾空白 + 折叠连续空白」，这是用户拍板的口径：
/// 更激进的归一化（全角转半角、标点归一）会拿音质换命中率，
/// 因为标点直接影响 TTS 的停顿与语调。
/// </summary>
public static class CacheKey
{
    /// <summary>DeepSeek TTS 的 pcm 输出格式标识。</summary>
    public const string DefaultFormat = "pcm";

    /// <summary>官方默认值。改变它会改变朗读结果，因此也进键。</summary>
    public const bool DefaultFilterMarkdown = true;

    /// <summary>取 32 个十六进制字符（128 位）足够，同时让文件名保持可读。</summary>
    private const int KeyLength = 32;

    /// <summary>去首尾空白，并把任意连续空白折叠成一个半角空格。</summary>
    public static string NormalizeText(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var trimmed = text.AsSpan().Trim();
        var builder = new StringBuilder(trimmed.Length);
        var lastWasSpace = false;

        foreach (var ch in trimmed)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!lastWasSpace)
                {
                    builder.Append(' ');
                    lastWasSpace = true;
                }
            }
            else
            {
                builder.Append(ch);
                lastWasSpace = false;
            }
        }

        return builder.ToString();
    }

    /// <summary>计算缓存键（小写十六进制，长度 <see cref="KeyLength"/>）。</summary>
    /// <param name="producer">合成器身份标识，见 <c>ITtsClient.CacheIdentity</c>。</param>
    public static string Compute(
        string text,
        string voiceId,
        string producer,
        string format = DefaultFormat,
        bool filterMarkdown = DefaultFilterMarkdown)
    {
        // 用单元分隔符（U+001F）拼接：它不可能出现在正常文本里，避免拼接歧义
        var payload = string.Join(
            '\u001F',
            producer,
            NormalizeText(text),
            voiceId,
            format,
            filterMarkdown ? "md=1" : "md=0");

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexStringLower(hash)[..KeyLength];
    }
}
