using WhaleSong.Tts;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>
/// 计费字符规则的回归测试。
///
/// 这些断言值不是我推的，是对照官方文档 + 实测校准过的：
/// 「汉字算 2 个字符，英文字母、数字、空格等其他字符算 1 个」。
/// 一个汉字 = ¥0.0003（折扣价），已由 tools/TtsSmokeTest 的真实调用验证。
/// </summary>
public sealed class BillingEstimatorTests
{
    [Theory]
    [InlineData("", 0)]
    [InlineData(null, 0)]
    [InlineData("你好", 4)]                 // 2 个汉字 × 2
    [InlineData("我马上到", 8)]              // 3 个汉字 × 2
    [InlineData("Hello", 5)]                // 5 个英文字母
    [InlineData("123", 3)]                  // 数字
    [InlineData("   ", 3)]                  // 三个空格
    [InlineData("你好, world!", 12)]        // 汉字 4 + ", world!" 8
    public void CountBillingChars_FollowsOfficialRule(string? text, int expected)
    {
        Assert.Equal(expected, BillingEstimator.CountBillingChars(text));
    }

    /// <summary>中文标点不是汉字，按官方规则计 1 个字符。</summary>
    [Fact]
    public void CountBillingChars_CountsChinesePunctuationAsOne()
    {
        Assert.Equal(1, BillingEstimator.CountBillingChars("，"));
        Assert.Equal(1, BillingEstimator.CountBillingChars("。"));
        Assert.Equal(1, BillingEstimator.CountBillingChars("！"));
    }

    /// <summary>
    /// 代理对必须按码点计算，不能按 char 计算。
    /// emoji 在 UTF-16 里占 2 个 char，但它是「1 个非汉字字符」，所以应当计 1。
    /// 如果实现里用了 text.Length 而不是 Rune 枚举，这条会失败。
    /// </summary>
    [Fact]
    public void CountBillingChars_TreatsSurrogatePairAsSingleCharacter()
    {
        Assert.Equal(1, BillingEstimator.CountBillingChars("🐋"));
        // 汉字 + emoji = 2 + 1
        Assert.Equal(3, BillingEstimator.CountBillingChars("鲸🐋"));
    }

    /// <summary>扩展区汉字（如生僻字）也算汉字，计 2 个字符。</summary>
    [Fact]
    public void CountBillingChars_IncludesCjkExtensionA()
    {
        // U+3400 是 CJK 扩展 A 的第一个码点
        Assert.Equal(2, BillingEstimator.CountBillingChars("\u3400"));
    }

    [Fact]
    public void EstimateYuan_MatchesDiscountPrice()
    {
        // 折扣价 1.5 元 / 10,000 字符：一个汉字（2 字符）= 0.0003 元
        Assert.Equal(0.0003m, BillingEstimator.EstimateYuan(2, BillingEstimator.DiscountedYuanPerTenThousandChars));

        // 10,000 字符正好 1.5 元
        Assert.Equal(1.5m, BillingEstimator.EstimateYuan(10_000, BillingEstimator.DiscountedYuanPerTenThousandChars));

        // 刊例价 3 元 / 10,000 字符
        Assert.Equal(3.0m, BillingEstimator.EstimateYuan(10_000, BillingEstimator.ListYuanPerTenThousandChars));
    }

    [Fact]
    public void EstimateYuan_ZeroCharsIsZero()
    {
        Assert.Equal(0m, BillingEstimator.EstimateYuan(0, BillingEstimator.DiscountedYuanPerTenThousandChars));
    }

    /// <summary>单次请求上限是官方硬限制，改它等于改产品行为，所以钉住。</summary>
    [Fact]
    public void MaxBillingCharsPerRequest_IsOfficialLimit()
    {
        Assert.Equal(10_000, BillingEstimator.MaxBillingCharsPerRequest);
    }

    /// <summary>品牌价目常量也不该被随手改动。</summary>
    [Fact]
    public void PriceConstants_MatchOfficialPricing()
    {
        Assert.Equal(3.0m, BillingEstimator.ListYuanPerTenThousandChars);
        Assert.Equal(1.5m, BillingEstimator.DiscountedYuanPerTenThousandChars);
    }
}
