using System;
using System.Threading;
using System.Threading.Tasks;
using WhaleSong.Audio;
using WhaleSong.Cache;
using WhaleSong.Tts;

namespace WhaleSong.Speech;

/// <summary>
/// 播报编排：查缓存 → 未命中则合成 → 写缓存 → 交给播放层。
///
/// 为什么单独抽出来而不是写在 ViewModel 里：
/// 这段逻辑的三个行为（命中不花钱、未命中才调接口、命中要更新 LRU）
/// 都是可测且必须被测的，而 ViewModel 绑着 Avalonia 的 DispatcherTimer，
/// 单测要么拖进 headless 依赖、要么就只能靠手工验。
///
/// 它是无状态的：不记会话累计、不碰 UI，费用口径由构造时给的委托决定。
/// </summary>
public sealed class SpeechPipeline(
    ITtsClient ttsClient,
    IAudioOutput audioOutput,
    AudioCache cache,
    Func<decimal> yuanPerTenThousandChars)
{
    /// <summary>
    /// 把一句话变成声音。
    /// </summary>
    /// <param name="text">原文（未规范化）。</param>
    /// <param name="voiceId">音色 ID，参与缓存键。</param>
    /// <param name="billingChars">该文本的计费字符数，用于算费用与写索引。</param>
    /// <param name="cancellationToken">取消即放弃，不入缓存、不计费。</param>
    /// <param name="bypassCache">
    /// 为 true 时**忽略缓存、重新合成一次**（「重新生成」按钮用）。
    /// 合成结果会覆盖同键的旧缓存，这样下次正常播放拿到的就是新音频。
    /// </param>
    /// <exception cref="OperationCanceledException">被取消。</exception>
    public async Task<SpeechOutcome> SpeakAsync(
        string text,
        string voiceId,
        int billingChars,
        CancellationToken cancellationToken,
        bool bypassCache = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        // producer 进键：换合成器就必然换键，占位音与真实朗读不会互相命中
        var key = CacheKey.Compute(text, voiceId, ttsClient.CacheIdentity);

        // 命中：直接播，一分钱不花，同时把这条的最近访问时间刷新（LRU 依据）
        if (!bypassCache && cache.TryGet(key, out var cached) && cached.Length > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            audioOutput.Enqueue(cached);
            return new SpeechOutcome(CacheHit: true, CostYuan: 0m, AudioBytes: cached.Length);
        }

        // 未命中（或要求重新生成）：真花钱
        var pcm = await ttsClient
            .SynthesizePcmAsync(text, voiceId, cancellationToken)
            .ConfigureAwait(false);

        // 合成回来但已被取消：不入缓存（避免把半截数据固化），也不播
        cancellationToken.ThrowIfCancellationRequested();

        cache.Put(key, pcm, CacheKey.NormalizeText(text), voiceId, billingChars);
        audioOutput.Enqueue(pcm);

        // 占位音不产生费用，不能按真实单价记账（实测踩过：占位音被记了钱）
        var cost = ttsClient.IncursCost
            ? BillingEstimator.EstimateYuan(billingChars, yuanPerTenThousandChars())
            : 0m;
        return new SpeechOutcome(CacheHit: false, CostYuan: cost, AudioBytes: pcm.Length);
    }
}
