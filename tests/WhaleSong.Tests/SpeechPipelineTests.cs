using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WhaleSong.Cache;
using WhaleSong.Speech;
using WhaleSong.Tts;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>
/// 播报编排的行为：命中不花钱、未命中才调接口、命中要刷新 LRU、取消不入缓存。
///
/// 这几条是用户直接可感知的（"重打同一句话会不会再扣钱"），
/// 也是把逻辑从 ViewModel 里抽出来的全部理由。
/// </summary>
public sealed class SpeechPipelineTests : IDisposable
{
    private readonly string _dir;
    private readonly FakeAudioOutput _audio = new();

    public SpeechPipelineTests()
    {
        _dir = TestPaths.CreateTempDirectory("pipeline");
    }

    public void Dispose() => TestPaths.TryDelete(_dir);

    private (SpeechPipeline Pipeline, FakeTtsClient Tts, AudioCache Cache) Build(long maxBytes = AudioCache.DefaultMaxBytes)
    {
        var tts = new FakeTtsClient();
        var cache = new AudioCache(_dir, maxBytes);
        var pipeline = new SpeechPipeline(
            tts,
            _audio,
            cache,
            () => BillingEstimator.DiscountedYuanPerTenThousandChars);
        return (pipeline, tts, cache);
    }

    [Fact]
    public async Task FirstCall_MissesCache_InvokesTts_AndPersists()
    {
        var (pipeline, tts, cache) = Build();

        var outcome = await pipeline.SpeakAsync("你好", "stella", billingChars: 4, CancellationToken.None);

        Assert.False(outcome.CacheHit);
        Assert.Equal(1, tts.CallCount);
        Assert.Single(_audio.Enqueued);
        Assert.Equal(1, cache.Count);

        // 4 计费字符 / 10000 × 1.5 元 = 0.0006
        Assert.Equal(0.0006m, outcome.CostYuan);
    }

    /// <summary>这条就是「缓存命中不花钱」的可执行证明。</summary>
    [Fact]
    public async Task SecondCall_HitsCache_DoesNotInvokeTts_AndCostsNothing()
    {
        var (pipeline, tts, _) = Build();

        var first = await pipeline.SpeakAsync("你好", "stella", 4, CancellationToken.None);
        var second = await pipeline.SpeakAsync("你好", "stella", 4, CancellationToken.None);

        Assert.False(first.CacheHit);
        Assert.True(second.CacheHit);
        Assert.Equal(1, tts.CallCount);           // 只调了一次
        Assert.Equal(0m, second.CostYuan);        // 第二次免费
        Assert.Equal(2, _audio.Enqueued.Count);   // 两次都播了
    }

    [Fact]
    public async Task SameText_DifferentVoice_IsSeparateCacheEntry()
    {
        var (pipeline, tts, cache) = Build();

        await pipeline.SpeakAsync("你好", "stella", 4, CancellationToken.None);
        var tide = await pipeline.SpeakAsync("你好", "tide", 4, CancellationToken.None);

        Assert.False(tide.CacheHit);
        Assert.Equal(2, tts.CallCount);
        Assert.Equal(2, cache.Count);
    }

    [Fact]
    public async Task WhitespaceOnlyDifference_HitsTheSameCacheEntry()
    {
        var (pipeline, tts, _) = Build();

        await pipeline.SpeakAsync("我马上到", "stella", 8, CancellationToken.None);
        var padded = await pipeline.SpeakAsync("  我马上到\n", "stella", 8, CancellationToken.None);

        Assert.True(padded.CacheHit);
        Assert.Equal(1, tts.CallCount);
    }

    [Fact]
    public async Task CacheHit_RefreshesLastAccess()
    {
        var (pipeline, tts, cache) = Build();

        await pipeline.SpeakAsync("甲", "stella", 2, CancellationToken.None);
        var key = CacheKey.Compute("甲", "stella", tts.CacheIdentity);

        var before = cache.Snapshot().Single(e => e.Key == key).LastAccessUtc;
        // 用 TestContext 的取消令牌，满足 xUnit1051（测试被中止时能及时响应）
        await Task.Delay(20, TestContext.Current.CancellationToken);
        await pipeline.SpeakAsync("甲", "stella", 2, CancellationToken.None);
        var after = cache.Snapshot().Single(e => e.Key == key).LastAccessUtc;

        Assert.True(after > before, "命中缓存时必须刷新最近访问时间，否则 LRU 会先淘汰常说的句子");
    }

    [Fact]
    public async Task Cancellation_Propagates_AndDoesNotCacheHandlePartialAudio()
    {
        var (pipeline, tts, cache) = Build();
        tts.DelayUntilCancelled = true;

        using var cts = new CancellationTokenSource();
        var task = pipeline.SpeakAsync("会被取消", "stella", 8, cts.Token);
        cts.CancelAfter(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);

        Assert.Equal(0, cache.Count);
        Assert.Empty(_audio.Enqueued);
    }

    [Fact]
    public async Task EmptyText_IsRejected()
    {
        var (pipeline, _, _) = Build();

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => pipeline.SpeakAsync("   ", "stella", 0, CancellationToken.None));
    }

    [Fact]
    public async Task CostReflectsInjectedPriceBasis()
    {
        var tts = new FakeTtsClient();
        var cache = new AudioCache(_dir);
        // 换成刊例价 3 元 / 10000 字符
        var pipeline = new SpeechPipeline(tts, _audio, cache, () => BillingEstimator.ListYuanPerTenThousandChars);

        var outcome = await pipeline.SpeakAsync("测试", "stella", 4, CancellationToken.None);

        Assert.Equal(0.0012m, outcome.CostYuan); // 4 / 10000 × 3
    }

    /// <summary>
    /// 缓存目录不可用时，播报必须照常工作（只是每次都花钱）。
    /// 这条来自实测：受限环境里 %LOCALAPPDATA% 不可写，当时缓存失败直接打断了主流程。
    /// </summary>
    [Fact]
    public async Task CacheUnavailable_StillSpeaks()
    {
        var blocker = System.IO.Path.Combine(_dir, "blocked-cache");
        System.IO.File.WriteAllText(blocker, "x");

        var tts = new FakeTtsClient();
        var cache = new AudioCache(blocker);
        var pipeline = new SpeechPipeline(tts, _audio, cache, () => BillingEstimator.DiscountedYuanPerTenThousandChars);

        Assert.False(cache.IsAvailable);

        var outcome = await pipeline.SpeakAsync("你好", "stella", 4, CancellationToken.None);

        Assert.False(outcome.CacheHit);
        Assert.Equal(1, tts.CallCount);
        Assert.Single(_audio.Enqueued); // 照样出声
    }

    /// <summary>
    /// 回归测试（用户实测报障）：
    /// 没配 Key 时先说过一句 → 占位音进了缓存 → 配好 Key 后再说同一句 →
    /// 必须重新走真实合成，绝不能命中那条占位音的缓存。
    /// 根因是缓存键里缺「合成器身份」这一维。
    /// </summary>
    [Fact]
    public async Task SwitchingFromPlaceholderToRealClient_DoesNotReusePlaceholderCache()
    {
        var cache = new AudioCache(_dir);

        // 第一阶段：没有 Key，占位音把这句话写进了缓存
        var tone = new FakeTtsClient { CacheIdentity = "tone-placeholder", IncursCost = false };
        var tonePipeline = new SpeechPipeline(tone, _audio, cache, () => BillingEstimator.DiscountedYuanPerTenThousandChars);
        var toneOutcome = await tonePipeline.SpeakAsync("111", "stella", 3, CancellationToken.None);

        Assert.False(toneOutcome.CacheHit);
        Assert.Equal(0m, toneOutcome.CostYuan); // 占位音不花钱，不该记账

        // 第二阶段：配好 Key，换成真实接口，同一句话必须真去合成
        var real = new FakeTtsClient { CacheIdentity = "deepseek-tts", IncursCost = true };
        var realPipeline = new SpeechPipeline(real, _audio, cache, () => BillingEstimator.DiscountedYuanPerTenThousandChars);
        var realOutcome = await realPipeline.SpeakAsync("111", "stella", 3, CancellationToken.None);

        Assert.False(realOutcome.CacheHit);
        Assert.Equal(1, real.CallCount);
        Assert.True(realOutcome.CostYuan > 0m);

        // 反过来：真实接口的这一条不能被占位音管线命中
        var toneAgain = await tonePipeline.SpeakAsync("111", "stella", 3, CancellationToken.None);
        Assert.True(toneAgain.CacheHit); // 占位音自己那条还在
        Assert.Equal(1, tone.CallCount);
    }

    /// <summary>占位音不该被记进费用统计——用户实测看到过「嘟嘟嘟还扣钱」。</summary>
    [Fact]
    public async Task PlaceholderClient_ChargesNothing()
    {
        var tts = new FakeTtsClient { CacheIdentity = "tone-placeholder", IncursCost = false };
        var cache = new AudioCache(_dir);
        var pipeline = new SpeechPipeline(tts, _audio, cache, () => BillingEstimator.DiscountedYuanPerTenThousandChars);

        var outcome = await pipeline.SpeakAsync("你好", "stella", 400, CancellationToken.None);

        Assert.Equal(0m, outcome.CostYuan);
    }

    /// <summary>
    /// 「重新生成」按钮的行为：忽略缓存重新合成，并把新音频覆盖进同键缓存，
    /// 此后正常播放拿到的就是新音频。
    /// </summary>
    [Fact]
    public async Task BypassCache_RegeneratesAndOverwritesCachedEntry()
    {
        var (pipeline, tts, cache) = Build();

        var first = await pipeline.SpeakAsync("你好", "stella", 4, CancellationToken.None);
        Assert.False(first.CacheHit);
        Assert.Equal(1, tts.CallCount);

        var cached = await pipeline.SpeakAsync("你好", "stella", 4, CancellationToken.None);
        Assert.True(cached.CacheHit);
        Assert.Equal(1, tts.CallCount);

        // 绕过缓存：必须再合成一次、产生费用
        var regenerated = await pipeline.SpeakAsync("你好", "stella", 4, CancellationToken.None, bypassCache: true);
        Assert.False(regenerated.CacheHit);
        Assert.Equal(2, tts.CallCount);
        Assert.True(regenerated.CostYuan > 0m);

        // 覆盖后，正常播放又命中缓存，且不再调接口
        var after = await pipeline.SpeakAsync("你好", "stella", 4, CancellationToken.None);
        Assert.True(after.CacheHit);
        Assert.Equal(2, tts.CallCount);
        Assert.Equal(1, cache.Count);
    }
}
