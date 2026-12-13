using System.Threading;
using System.Threading.Tasks;
using WhaleSong.Tts;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>
/// <see cref="FallbackTtsClient"/> 的切换逻辑：有没有 Key 决定用真实接口还是本地占位音。
///
/// 这条值得测，因为它承载了一个用户可见的承诺——「在设置里填完 Key 立即生效，不用重启」。
/// 而且它不需要联网就能验证：只看它选了哪个实现、以及无 Key 时是否真的产出占位音。
/// </summary>
public sealed class FallbackTtsClientTests
{
    [Fact]
    public void WithoutKey_UsesLocalTonePlaceholder()
    {
        using var client = new FallbackTtsClient(() => null, 24000);

        Assert.Contains("占位音", client.DisplayName);
    }

    [Fact]
    public void WithKey_UsesDeepSeek()
    {
        using var client = new FallbackTtsClient(() => "sk-test-not-a-real-key", 24000);

        Assert.Equal("DeepSeek TTS", client.DisplayName);
    }

    /// <summary>Key 在运行期被填入或清除时，行为要跟着变 —— 这正是「不必重启」的验证点。</summary>
    [Fact]
    public void SwitchingKeyAtRuntime_TakesEffectImmediately()
    {
        string? key = null;
        using var client = new FallbackTtsClient(() => key, 24000);

        Assert.Contains("占位音", client.DisplayName);

        key = "sk-test-not-a-real-key";
        Assert.Equal("DeepSeek TTS", client.DisplayName);

        key = "   ";  // 纯空白等同于没有
        Assert.Contains("占位音", client.DisplayName);
    }

    [Fact]
    public async Task WithoutKey_ProducesPlaceholderAudio()
    {
        using var client = new FallbackTtsClient(() => null, 24000);

        var pcm = await client.SynthesizePcmAsync("你好", "stella", CancellationToken.None);

        Assert.NotEmpty(pcm);
        Assert.Equal(0, pcm.Length % 2); // 16-bit 采样，字节数必须是偶数
    }
}
