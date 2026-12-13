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
    /// 合成一段文本。
    /// </summary>
    /// <param name="text">要朗读的文本。</param>
    /// <param name="voiceId">音色 ID（官方只有 <c>stella</c> 与 <c>tide</c>）。</param>
    /// <param name="cancellationToken">取消。注意服务端不支持中断后续传，取消后已计费的部分不退。</param>
    /// <returns>24kHz / 16-bit / 单声道 原始 PCM。</returns>
    Task<byte[]> SynthesizePcmAsync(string text, string voiceId, CancellationToken cancellationToken);
}
