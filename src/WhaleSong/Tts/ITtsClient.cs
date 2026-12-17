using System.Threading;
using System.Threading.Tasks;

namespace WhaleSong.Tts;

/// <summary>
/// 语音合成客户端。
///
/// 输出契约：**24kHz / 16-bit / 单声道 的原始 PCM**（无容器、无文件头）。
/// 这样音频层可以直接喂给播放缓冲，中间不需要解码。
/// DeepSeek TTS 的 <c>format: "pcm"</c> 正是这个格式。
/// </summary>
public interface ITtsClient
{
    /// <summary>给人看的名字，显示在状态条上（例如用来区分真实接口与本地占位实现）。</summary>
    string DisplayName { get; }

    /// <summary>
    /// 这个合成器产出的音频的**身份标识**，会被算进缓存键。
    ///
    /// 为什么必须有它：同一段文本用不同实现合成出来的东西完全不同
    /// （本地占位音是嘀嘀嘀，真实接口是朗读）。实测踩过：没配 Key 时听过的句子
    /// 把占位音写进了缓存，配好 Key 之后再说同一句 → 命中缓存 → 放的还是占位音。
    /// 把身份烙进键里，换实现就必然换键，不会串味。
    /// </summary>
    string CacheIdentity { get; }

    /// <summary>
    /// 这个合成器是否会产生真实费用。本地占位音为 false ——
    /// 它一分钱不花，不该被记进费用统计（实测也踩过：占位音被按真实价格记账）。
    /// </summary>
    bool IncursCost { get; }

    /// <summary>
    /// 合成一段文本。
    /// </summary>
    /// <param name="text">要朗读的文本。</param>
    /// <param name="voiceId">音色 ID（官方只有 <c>stella</c> 与 <c>tide</c>）。</param>
    /// <param name="cancellationToken">取消。注意服务端不支持中断后续传，取消后已计费的部分不退。</param>
    /// <returns>24kHz / 16-bit / 单声道 原始 PCM。</returns>
    Task<byte[]> SynthesizePcmAsync(string text, string voiceId, CancellationToken cancellationToken);
}
