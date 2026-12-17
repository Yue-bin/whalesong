using System;
using System.Threading;
using System.Threading.Tasks;

namespace WhaleSong.Tts;

/// <summary>
/// 本地占位实现：不联网、不花钱，合成一段提示音。
///
/// 它存在的意义是让「UI + 音频链路 + OOPZ 采集」这三件事可以先被独立验证，
/// 而不用每次调试都花真钱。真正接 DeepSeek 的是 <c>DeepSeekTtsClient</c>。
///
/// 换掉它只需要改 App.xaml.cs 组合根里那一行。
/// </summary>
public sealed class ToneTtsClient(int sampleRate) : ITtsClient
{
    // 一句「话」听起来大概是这个调调：几个音符的琶音
    private static readonly double[] Motif = [523.25, 659.25, 783.99, 1046.50];

    public string DisplayName => "本地占位音（未接 TTS）";

    /// <summary>与真实接口区分开：占位音和朗读绝不能互相命中缓存。</summary>
    public string CacheIdentity => "tone-placeholder";

    /// <summary>占位音不联网、不花钱，不该被记进费用统计。</summary>
    public bool IncursCost => false;

    public Task<byte[]> SynthesizePcmAsync(string text, string voiceId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // 时长跟文本长度正相关，这样长文本听起来就长，便于判断链路是否真的在播
        var seconds = Math.Clamp(text.Length * 0.05, 0.6, 6.0);
        return Task.FromResult(SynthesizeMotif(sampleRate, seconds));
    }

    private static byte[] SynthesizeMotif(int rate, double seconds)
    {
        const double noteSeconds = 0.16;
        const double gapSeconds = 0.05;
        var loopSeconds = Motif.Length * (noteSeconds + gapSeconds);
        var loops = Math.Max(1, (int)Math.Round(seconds / loopSeconds));

        var totalSamples = (int)(loops * loopSeconds * rate);
        var pcm = new byte[totalSamples * 2];
        var index = 0;

        for (var loop = 0; loop < loops; loop++)
        {
            for (var n = 0; n < Motif.Length && index < totalSamples; n++)
            {
                // 每个循环整体升半音，避免循环接缝处听不出边界
                var freq = Motif[n] * (1.0 + loop * 0.02);
                index = WriteNote(pcm, index, totalSamples, rate, freq, noteSeconds);
                index = WriteSilence(pcm, index, totalSamples, rate, gapSeconds);
            }
        }

        return pcm;
    }

    private static int WriteNote(byte[] pcm, int start, int total, int rate, double freqHz, double seconds)
    {
        var count = (int)(seconds * rate);
        var attack = (int)(0.008 * rate);
        var release = (int)(0.030 * rate);

        for (var i = 0; i < count && start < total; i++, start++)
        {
            var t = (double)i / rate;

            // 简易包络：淡入淡出，避免爆音
            double env = 1.0;
            if (i < attack) env = (double)i / attack;
            else if (i > count - release) env = Math.Max(0.0, (double)(count - i) / release);

            // 基频 + 一点二次谐波，听起来不那么像纯蜂鸣器
            var v = Math.Sin(2 * Math.PI * freqHz * t) * 0.8
                  + Math.Sin(2 * Math.PI * freqHz * 2 * t) * 0.2;

            var s = (short)(v * env * 0.30 * short.MaxValue);
            pcm[start * 2] = (byte)(s & 0xFF);
            pcm[start * 2 + 1] = (byte)((s >> 8) & 0xFF);
        }

        return start;
    }

    private static int WriteSilence(byte[] pcm, int start, int total, int rate, double seconds)
    {
        var count = (int)(seconds * rate);
        for (var i = 0; i < count && start < total; i++, start++)
        {
            pcm[start * 2] = 0;
            pcm[start * 2 + 1] = 0;
        }

        return start;
    }
}
