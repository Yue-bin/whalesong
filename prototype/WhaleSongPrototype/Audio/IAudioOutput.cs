using System;
using System.Threading.Tasks;

namespace WhaleSongPrototype.Audio;

/// <summary>
/// 播放输出的抽象。存在的唯一理由是 MVVM：ViewModel 不该知道 NAudio 的存在。
/// </summary>
public interface IAudioOutput : IDisposable
{
    /// <summary>我们喂给它的 PCM 采样率（DeepSeek TTS 的 pcm 是 24kHz）。</summary>
    int SampleRate { get; }

    /// <summary>已经排队但还没播完的时长，用来判断「还在说话」。</summary>
    TimeSpan BufferedDuration { get; }

    /// <summary>渲染会话是否还活着。OOPZ 只有在会话活着时才能采到我们。</summary>
    bool IsSessionAlive { get; }

    /// <summary>当前输出端点的可读名字，显示用。</summary>
    string DeviceName { get; }

    /// <summary>
    /// 真正把设备打开。
    /// 必须是异步的：NAudio 3.x 的 <c>WithDefaultDeviceStreamRouting()</c>（跟随系统默认设备）
    /// 是**异步激活**的，用同步的 <c>Build()</c> 会直接抛
    /// <c>InvalidOperationException: ... call BuildAsync() instead of Build()</c>。
    /// </summary>
    Task StartAsync();

    void Enqueue(byte[] pcm);

    /// <summary>立刻丢掉所有未播的音频（「打断」只能这么做，API 不支持中断后续传）。</summary>
    void StopAndClear();
}
