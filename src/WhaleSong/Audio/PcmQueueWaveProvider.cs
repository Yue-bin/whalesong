using System;
using System.Collections.Generic;
using NAudio.Wave;

namespace WhaleSong.Audio;

/// <summary>
/// 按队列播放的 PCM 波形源，用来替代 <c>BufferedWaveProvider</c>。
///
/// 为什么换掉它：<c>BufferedWaveProvider</c> 的容量在构造时就固定了（代码里曾是 60 秒），
/// 并且 <c>DiscardOnBufferOverflow = true</c> —— 超过容量的那部分会被**静默丢掉**。
/// 实测长句（几百字 → 音频超过 60 秒）会出现「读一半就停」，就是尾部被丢了。
///
/// 这里改成不设上限的块队列：每段 PCM 原样排进去，读完一块取下一块。
/// 缓冲空了输出静音而不是让 Read 返回 0 —— 渲染会话因此永不中断，
/// 目标进程始终有声音输出，OOPZ 的进程采集才不会只拿到静音。
/// </summary>
internal sealed class PcmQueueWaveProvider : IWaveProvider
{
    private readonly object _gate = new();
    private readonly Queue<byte[]> _chunks = new();

    private int _offsetInHead;   // 当前队首这一块已经读到哪
    private long _bufferedBytes; // 尚未播放的字节数

    public PcmQueueWaveProvider(int sampleRate, int channels = 1, int bitsPerSample = 16)
    {
        WaveFormat = new WaveFormat(sampleRate, bitsPerSample, channels);
        _bytesPerSecond = (long)sampleRate * channels * (bitsPerSample / 8);
    }

    private readonly long _bytesPerSecond;

    public WaveFormat WaveFormat { get; }

    /// <summary>排队等待播放的音频时长。</summary>
    public TimeSpan BufferedDuration
    {
        get
        {
            lock (_gate)
            {
                return _bytesPerSecond <= 0
                    ? TimeSpan.Zero
                    : TimeSpan.FromSeconds((double)_bufferedBytes / _bytesPerSecond);
            }
        }
    }

    /// <summary>把一段 PCM 排到队尾。允许超过任意长度 —— 没有容量上限。</summary>
    public void AddSamples(byte[] pcm)
    {
        ArgumentNullException.ThrowIfNull(pcm);
        if (pcm.Length == 0) return;

        lock (_gate)
        {
            _chunks.Enqueue(pcm);
            _bufferedBytes += pcm.Length;
        }
    }

    /// <summary>丢弃所有排队数据（「停止」只丢本地缓冲，服务端已计费的不退）。</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _chunks.Clear();
            _offsetInHead = 0;
            _bufferedBytes = 0;
        }
    }

    /// <summary>
    /// 始终返回 <paramref name="count"/>（等价于 BufferedWaveProvider 的 ReadFully）：
    /// 数据不够时余下部分填 0 = 静音。返回满长度是为了让渲染会话保持活跃。
    /// </summary>
    public int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return ReadCore(buffer.AsSpan(offset, count));
    }

    /// <summary>NAudio 3 的 IWaveProvider 还要求这个 Span 重载。</summary>
    public int Read(Span<byte> buffer) => ReadCore(buffer);

    private int ReadCore(Span<byte> destination)
    {
        var count = destination.Length;

        lock (_gate)
        {
            var written = 0;

            while (written < count && _chunks.Count > 0)
            {
                var head = _chunks.Peek();
                var available = head.Length - _offsetInHead;
                if (available <= 0)
                {
                    _chunks.Dequeue();
                    _offsetInHead = 0;
                    continue;
                }

                var take = Math.Min(available, count - written);

                // 16 位采样必须成对搬，不能把半个采样塞进缓冲
                if ((take & 1) == 1) take--;

                if (take <= 0)
                {
                    // count - written 只剩 1 字节：无法再搬整采样，余下交给静音填充
                    break;
                }

                head.AsSpan(_offsetInHead, take).CopyTo(destination.Slice(written, take));
                written += take;
                _offsetInHead += take;
                _bufferedBytes -= take;

                if (_offsetInHead >= head.Length)
                {
                    _chunks.Dequeue();
                    _offsetInHead = 0;
                }
            }

            if (written < count)
            {
                destination.Slice(written).Clear();
            }

            return count;
        }
    }
}
