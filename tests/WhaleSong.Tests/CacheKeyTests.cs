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
    private const string Producer = "deepseek-tts";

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
        var plain = CacheKey.Compute("我马上到", "stella", Producer);
        var padded = CacheKey.Compute("  我马上到\n", "stella", Producer);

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
            CacheKey.Compute("我马上到", "stella", Producer),
            CacheKey.Compute("我  马上到", "stella", Producer));
    }

    [Theory]
    [InlineData("stella", "tide")]
    [InlineData("stella", "stella ")]  // 音色 ID 不做规范化，这属于不同音色
    public void Compute_DifferentVoice_ProducesDifferentKey(string voiceA, string voiceB)
    {
        Assert.NotEqual(
            CacheKey.Compute("同一句话", voiceA, Producer),
            CacheKey.Compute("同一句话", voiceB, Producer));
    }

    [Fact]
    public void Compute_DifferentFormat_ProducesDifferentKey()
    {
        Assert.NotEqual(
            CacheKey.Compute("同一句话", "stella", Producer, "pcm"),
            CacheKey.Compute("同一句话", "stella", Producer, "wav"));
    }

    /// <summary>
    /// filterMarkdown 由服务端执行，会改变实际朗读的文本，
    /// 所以它必须在键里 —— 否则关掉再打开就会命中错的东西。
    /// </summary>
    [Fact]
    public void Compute_DifferentFilterMarkdown_ProducesDifferentKey()
    {
        Assert.NotEqual(
            CacheKey.Compute("**粗体**", "stella", Producer, filterMarkdown: true),
            CacheKey.Compute("**粗体**", "stella", Producer, filterMarkdown: false));
    }

    /// <summary>
    /// 回归：合成器身份必须进键。
    /// 实测踩过——没配 Key 时把占位音写进缓存，配好 Key 后同一句放出来还是占位音。
    /// </summary>
    [Fact]
    public void Compute_DifferentProducer_ProducesDifferentKey()
    {
        Assert.NotEqual(
            CacheKey.Compute("同一句话", "stella", "tone-placeholder"),
            CacheKey.Compute("同一句话", "stella", "deepseek-tts"));
    }

    [Fact]
    public void Compute_DifferentText_ProducesDifferentKey()
    {
        Assert.NotEqual(
            CacheKey.Compute("你好", "stella", Producer),
            CacheKey.Compute("你好吗", "stella", Producer));
    }

    [Fact]
    public void Compute_IsDeterministic()
    {
        Assert.Equal(
            CacheKey.Compute("确定性", "tide", Producer),
            CacheKey.Compute("确定性", "tide", Producer));
    }

    [Fact]
    public void Compute_ReturnsLowercaseHexOfExpectedLength()
    {
        var key = CacheKey.Compute("格式检查", "stella", Producer);

        Assert.Equal(32, key.Length);
        Assert.Matches(new Regex("^[0-9a-f]{32}$"), key);
    }

    /// <summary>拼接歧义检查：不能让「ab」+「c」和「a」+「bc」撞成同一个键。</summary>
    [Fact]
    public void Compute_IsNotAmbiguousAcrossFieldBoundaries()
    {
        Assert.NotEqual(
            CacheKey.Compute("ab", "c", Producer),
            CacheKey.Compute("a", "bc", Producer));
    }
}
