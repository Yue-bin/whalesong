using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WhaleSong.Audio;
using WhaleSong.Tts;

namespace WhaleSong.Tests;

/// <summary>记录所有被推进来的音频，不真的打开设备。</summary>
internal sealed class FakeAudioOutput : IAudioOutput
{
    public List<byte[]> Enqueued { get; } = [];

    public int SampleRate => 24000;

    public TimeSpan BufferedDuration => TimeSpan.Zero;

    public bool IsSessionAlive => true;

    public string DeviceName => "Fake Device";

    public Task StartAsync() => Task.CompletedTask;

    public void Enqueue(byte[] pcm) => Enqueued.Add(pcm);

    public void StopAndClear() => Enqueued.Clear();

    public void Dispose() { }
}

/// <summary>可控的合成客户端：记录调用次数，返回固定 PCM。</summary>
internal sealed class FakeTtsClient : ITtsClient
{
    private readonly byte[] _pcm;

    public FakeTtsClient(int pcmBytes = 128)
    {
        _pcm = new byte[pcmBytes];
        for (var i = 0; i < pcmBytes; i++) _pcm[i] = (byte)(i % 251);
    }

    public int CallCount { get; private set; }

    public string DisplayName => "Fake TTS";

    /// <summary>合成器身份，进缓存键。测试里可改，用来模拟「占位音 → 真实接口」的切换。</summary>
    public string CacheIdentity { get; set; } = "fake-tts";

    /// <summary>是否会产生费用。默认 true，保持既有测试的计费断言不变。</summary>
    public bool IncursCost { get; set; } = true;

    /// <summary>为 true 时模拟「请求发出后一直被取消」的行为。</summary>
    public bool DelayUntilCancelled { get; set; }

    public async Task<byte[]> SynthesizePcmAsync(string text, string voiceId, CancellationToken cancellationToken)
    {
        CallCount++;

        if (DelayUntilCancelled)
        {
            // 模拟长时间合成直到被取消
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return _pcm;
    }
}
