using System.Text.RegularExpressions;
using WhaleSong.Cache;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>
/// 缓存键的规范化与唯一性。
///
/// 这些规则决定了「重打同一句话会不会免费」以及「会不会串味」，
/// 两者都是用户可感知的行为，所以钉成测试。
/// </summary>
public sealed class CacheKeyTests
{
    [Theory]
    [InlineData("  你好  ", "你好")]                 // 去首尾空白
    [InlineData("你  好", "你 好")]                   // 折叠连续半角空格
    [InlineData("你\t\t好", "你 好")]                 // 制表符也算空白
    [InlineData("你\r\n好", "你 好")]                 // 换行也算空白
    [InlineData("a \t\r\n b", "a b")]                // 混合空白折叠成一个空格
    [InlineData("", "")]
    [InlineData("   ", "")]                          // 全空白退化为空串
    public void NormalizeText_CollapsesWhitespaceAndTrims(string input, string expected)
    {
        Assert.Equal(expected, CacheKey.NormalizeText(input));
    }

    [Fact]
    public void NormalizeText_DoesNotTouchFullWidthPunctuation()
    {
        // 标点影响 TTS 的停顿与语调，规范化不该动它
        Assert.Equal("你好，世界！", CacheKey.NormalizeText("  你好，世界！  "));
    }

    /// <summary>首尾空白与换行折叠后应当命中同一条缓存 —— 这是规范化的意义。</summary>
    [Fact]
    public void Compute_TrimsAndCollapsesEquivalentWhitespace()
    {
        var plain = CacheKey.Compute("我马上到", "stella");
        var padded = CacheKey.Compute("  我马上到\n", "stella");

        Assert.Equal(plain, padded);
    }

    /// <summary>
    /// 折叠只把「连续空白」压成一个空格，**不会把空格删掉**。
    /// 所以「我 马上到」与「我马上到」是两句不同的话，应当各自缓存 ——
    /// 词间空格会读出一个停顿，属于朗读内容的一部分。
    /// </summary>
    [Fact]
    public void Compute_InternalSpaceIsSignificant()
    {
        Assert.NotEqual(
            CacheKey.Compute("我马上到", "stella"),
            CacheKey.Compute("我  马上到", "stella"));
    }

    [Theory]
    [InlineData("stella", "tide")]
    [InlineData("stella", "stella ")]  // 音色 ID 不做规范化，这属于不同音色
    public void Compute_DifferentVoice_ProducesDifferentKey(string voiceA, string voiceB)
    {
        Assert.NotEqual(CacheKey.Compute("同一句话", voiceA), CacheKey.Compute("同一句话", voiceB));
    }

    [Fact]
    public void Compute_DifferentFormat_ProducesDifferentKey()
    {
        Assert.NotEqual(
            CacheKey.Compute("同一句话", "stella", "pcm"),
            CacheKey.Compute("同一句话", "stella", "wav"));
    }

    /// <summary>
    /// filterMarkdown 由服务端执行，会改变实际朗读的文本，
    /// 所以它必须在键里 —— 否则关掉再打开就会命中错的东西。
    /// </summary>
    [Fact]
    public void Compute_DifferentFilterMarkdown_ProducesDifferentKey()
    {
        Assert.NotEqual(
            CacheKey.Compute("**粗体**", "stella", filterMarkdown: true),
            CacheKey.Compute("**粗体**", "stella", filterMarkdown: false));
    }

    [Fact]
    public void Compute_DifferentText_ProducesDifferentKey()
    {
        Assert.NotEqual(CacheKey.Compute("你好", "stella"), CacheKey.Compute("你好吗", "stella"));
    }

    [Fact]
    public void Compute_IsDeterministic()
    {
        Assert.Equal(
            CacheKey.Compute("确定性", "tide"),
            CacheKey.Compute("确定性", "tide"));
    }

    [Fact]
    public void Compute_ReturnsLowercaseHexOfExpectedLength()
    {
        var key = CacheKey.Compute("格式检查", "stella");

        Assert.Equal(32, key.Length);
        Assert.Matches(new Regex("^[0-9a-f]{32}$"), key);
    }

    /// <summary>拼接歧义检查：不能让「ab」+「c」和「a」+「bc」撞成同一个键。</summary>
    [Fact]
    public void Compute_IsNotAmbiguousAcrossFieldBoundaries()
    {
        Assert.NotEqual(
            CacheKey.Compute("ab", "c"),
            CacheKey.Compute("a", "bc"));
    }
}
