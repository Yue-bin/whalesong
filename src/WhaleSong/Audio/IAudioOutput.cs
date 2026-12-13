using System;
using System.Threading.Tasks;

namespace WhaleSong.Audio;

/// <summary>
/// 播放输出。存在的理由是 MVVM：ViewModel 不该知道 NAudio 的存在。
///
/// 格式契约：所有喂进来的数据都是 <see cref="SampleRate"/> / 16-bit / 单声道 的**原始 PCM**。
/// 这正好等于 DeepSeek TTS 的 <c>format: "pcm"</c> 输出（官方文档：24kHz、16 位、单声道），
/// 所以中间不需要任何解码或重采样。
/// </summary>
public interface IAudioOutput : IDisposable
{
    /// <summary>采样率。DeepSeek TTS 的 pcm 是 24000。</summary>
    int SampleRate { get; }

    /// <summary>已排队但还没播完的时长，用来判断「还在说话」。</summary>
    TimeSpan BufferedDuration { get; }

    /// <summary>渲染会话是否还活着。目标进程没有渲染流时，OOPZ 的进程采集只能拿到静音。</summary>
    bool IsSessionAlive { get; }

    /// <summary>当前输出端点的可读名字，显示用。</summary>
    string DeviceName { get; }

    /// <summary>
    /// 打开设备。必须异步：NAudio 3.x 的 <c>WithDefaultDeviceStreamRouting()</c>
    /// （跟随系统默认设备）是异步激活的，用同步的 <c>Build()</c> 会抛
    /// <c>InvalidOperationException: ... call BuildAsync() instead of Build()</c>。
    /// </summary>
    Task StartAsync();

    /// <summary>把一段 PCM 追加进播放队列。</summary>
    void Enqueue(byte[] pcm);

    /// <summary>
    /// 立刻丢掉所有未播的音频。
    /// 这是唯一的「打断」手段 —— TTS 接口不支持中断后续传，
    /// 已经在服务端计费的部分不会退。
    /// </summary>
    void StopAndClear();
}
