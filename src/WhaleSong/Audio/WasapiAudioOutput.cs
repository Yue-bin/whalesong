using System;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using WhaleSong.Diagnostics;

namespace WhaleSong.Audio;

/// <summary>
/// 用 NAudio 3.x 的 WASAPI 共享模式播到**系统默认输出设备**。
///
/// 关键设计一：<see cref="BufferedWaveProvider.ReadFully"/> 设为 true。
/// 缓冲空了它输出静音而不是让播放停掉，同时满足两件事：
///   1. 渲染会话永不中断 —— 目标进程有活动渲染流，OOPZ 的进程采集才不是纯静音
///   2. 想播就播，不必每次重新打开设备
///
/// 关键设计二：<c>WithDefaultDeviceStreamRouting()</c> + <c>BuildAsync()</c>。
/// 前者让播放跟着系统默认设备的切换走（用户换耳机不会哑），后者是它的硬性要求。
/// </summary>
public sealed class WasapiAudioOutput : IAudioOutput
{
    private const int PcmSampleRate = 24000; // DeepSeek TTS pcm 输出：24kHz / 16-bit / 单声道

    private readonly BufferedWaveProvider _buffer;
    private WasapiPlayer? _player;
    private bool _disposed;

    public WasapiAudioOutput()
    {
        _buffer = new BufferedWaveProvider(
            new WaveFormat(PcmSampleRate, 16, 1),
            TimeSpan.FromSeconds(60))
        {
            DiscardOnBufferOverflow = true,
            ReadFully = true,
        };
    }

    public int SampleRate => PcmSampleRate;

    public TimeSpan BufferedDuration => _buffer.BufferedDuration;

    public bool IsSessionAlive => !_disposed && _player is { PlaybackState: PlaybackState.Playing };

    public string DeviceName
    {
        get
        {
            if (_player is null) return "(启动中)";

            // WithDefaultDeviceStreamRouting 不绑定具体设备对象，
            // 所以 WasapiPlayer.DeviceFriendlyName 会是 null。回退到自己枚举默认端点。
            try
            {
                if (!string.IsNullOrEmpty(_player.DeviceFriendlyName))
                    return _player.DeviceFriendlyName!;

                using var enumerator = new MMDeviceEnumerator();
                using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Console);
                return device.FriendlyName ?? "(未知设备)";
            }
            catch (Exception)
            {
                return "(未知设备)";
            }
        }
    }

    public async Task StartAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var builder = new WasapiPlayerBuilder()
            .WithDefaultDeviceStreamRouting()
            .WithSharedMode()
            .WithEventSync()
            .WithLatency(100);

        // 必须是 BuildAsync：默认设备流路由是异步激活的
        _player = await builder.BuildAsync().ConfigureAwait(false);

        _player.Init(_buffer);
        _player.Play();

        StartupLog.Write(
            $"WasapiPlayer.Play() 返回，PlaybackState={_player.PlaybackState}，源格式={_buffer.WaveFormat}");

#if DEBUG
        // 只在 Debug 里跑：枚举系统音频会话开销不小，且只是排障用
        AudioSessionDiagnostics.DumpAndName("WhaleSong");
#endif
    }

    public void Enqueue(byte[] pcm)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (pcm.Length == 0) return;
        _buffer.AddSamples(pcm, 0, pcm.Length);
    }

    public void StopAndClear()
    {
        if (_disposed) return;
        _buffer.ClearBuffer();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _player?.Stop(); } catch (Exception) { /* 关窗时设备可能已经没了 */ }
        _player?.Dispose();
        _player = null;
    }
}
