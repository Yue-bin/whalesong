using System;
using WhaleSong.Audio;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>
/// 播放队列的回归测试。
///
/// 换掉 BufferedWaveProvider 的原因就写在这里钉住：它容量固定（曾是 60 秒），
/// 配 DiscardOnBufferOverflow=true 会把超出部分静默丢掉 ——
/// 用户实测长句「读一半就停」。
/// </summary>
public sealed class PcmQueueWaveProviderTests
{
    private const int SampleRate = 24000;
    private const int BytesPerSecond = SampleRate * 2; // 16-bit 单声道

    private static byte[] Pattern(int bytes)
    {
        var data = new byte[bytes];
        for (var i = 0; i < bytes; i++) data[i] = (byte)(i % 251);
        return data;
    }

    [Fact]
    public void Read_WhenEmpty_ReturnsSilenceAndFullCount()
    {
        var provider = new PcmQueueWaveProvider(SampleRate);
        var buffer = new byte[1024];
        Array.Fill(buffer, (byte)0x7F);

        var read = provider.Read(buffer, 0, buffer.Length);

        Assert.Equal(buffer.Length, read);
        Assert.All(buffer, b => Assert.Equal(0, b));
    }

    /// <summary>长音频（90 秒，远超旧的 60 秒容量）必须完整读出来，一个字节都不能丢。</summary>
    [Fact]
    public void Read_LongAudio_IsNotTruncated()
    {
        var provider = new PcmQueueWaveProvider(SampleRate);

        const int seconds = 90;
        var chunk = BytesPerSecond; // 1 秒
        var data = Pattern(chunk * seconds);

        provider.AddSamples(data);

        Assert.Equal(TimeSpan.FromSeconds(seconds), provider.BufferedDuration);

        var readBack = new byte[data.Length];
        var buffer = new byte[chunk];

        for (var i = 0; i < seconds; i++)
        {
            var read = provider.Read(buffer, 0, buffer.Length);
            Assert.Equal(chunk, read);
            Buffer.BlockCopy(buffer, 0, readBack, i * chunk, chunk);
        }

        Assert.Equal(data, readBack);
        Assert.Equal(TimeSpan.Zero, provider.BufferedDuration);
    }

    [Fact]
    public void Read_CrossesChunkBoundaries()
    {
        var provider = new PcmQueueWaveProvider(SampleRate);
        var first = Pattern(100);
        var second = Pattern(100);

        provider.AddSamples(first);
        provider.AddSamples(second);

        var buffer = new byte[300];
        var read = provider.Read(buffer, 0, buffer.Length);

        Assert.Equal(300, read);
        Assert.Equal(first, buffer[..100]);
        Assert.Equal(second, buffer[100..200]);
        Assert.All(buffer[200..], b => Assert.Equal(0, b)); // 尾部静音
    }

    [Fact]
    public void Clear_DiscardsQueuedAudio()
    {
        var provider = new PcmQueueWaveProvider(SampleRate);
        provider.AddSamples(Pattern(BytesPerSecond));
        Assert.True(provider.BufferedDuration > TimeSpan.Zero);

        provider.Clear();

        Assert.Equal(TimeSpan.Zero, provider.BufferedDuration);

        var buffer = new byte[256];
        provider.Read(buffer, 0, buffer.Length);
        Assert.All(buffer, b => Assert.Equal(0, b));
    }

    [Fact]
    public void Read_OddCount_DoesNotSplitSamplesAcrossCalls()
    {
        var provider = new PcmQueueWaveProvider(SampleRate);
        var data = Pattern(16);
        provider.AddSamples(data);

        var first = new byte[5]; // 奇数长度：只能搬 4 字节整采样
        var read = provider.Read(first, 0, first.Length);

        Assert.Equal(5, read); // 接口仍要求返回请求的长度
        Assert.Equal(data[..4], first[..4]);
        Assert.Equal(0, first[4]);
    }
}
