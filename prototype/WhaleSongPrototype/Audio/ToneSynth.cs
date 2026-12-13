using System;

namespace WhaleSongPrototype.Audio;

/// <summary>
/// 「假 TTS」：不联网、不花钱，只合成一段能听出长短短的提示音，
/// 用来代替 DeepSeek 返回的音频，验证 OOPZ 到底能不能把我们的声音传出去。
/// </summary>
public static class ToneSynth
{
    // 一句「话」听起来大概是这个调调：几个音符的琶音
    private static readonly double[] Motif = [523.25, 659.25, 783.99, 1046.50];

    /// <summary>
    /// 合成一段 16-bit / 单声道 PCM。
    /// 时长跟「计费字符数」正相关，这样长文本听起来就长，便于判断链路是否真的在播。
    /// </summary>
    public static byte[] SynthesizeMotif(int sampleRate, int billingChars)
    {
        // 0.03 秒 / 字符，夹在 0.6s ~ 6s
        var seconds = Math.Clamp(billingChars * 0.03, 0.6, 6.0);

        var noteSeconds = 0.16;
        var gapSeconds = 0.05;
        var loopSeconds = Motif.Length * (noteSeconds + gapSeconds);
        var loops = Math.Max(1, (int)Math.Round(seconds / loopSeconds));

        var totalSamples = (int)(loops * loopSeconds * sampleRate);
        var pcm = new byte[totalSamples * 2];
        var index = 0;

        for (var loop = 0; loop < loops; loop++)
        {
            for (var n = 0; n < Motif.Length && index < totalSamples; n++)
            {
                // 每个音稍微升半度，避免循环处听不出接缝
                var freq = Motif[n] * (1.0 + loop * 0.02);
                index = WriteNote(pcm, index, totalSamples, sampleRate, freq, noteSeconds);
                index = WriteSilence(pcm, index, totalSamples, sampleRate, gapSeconds);
            }
        }

        return pcm;
    }

    private static int WriteNote(byte[] pcm, int startSample, int totalSamples, int sampleRate, double freqHz, double seconds)
    {
        var count = (int)(seconds * sampleRate);
        var attack = (int)(0.008 * sampleRate);
        var release = (int)(0.030 * sampleRate);

        for (var i = 0; i < count && startSample < totalSamples; i++, startSample++)
        {
            var t = (double)i / sampleRate;

            // 简易包络：淡入淡出，避免爆音
            double env = 1.0;
            if (i < attack) env = (double)i / attack;
            else if (i > count - release) env = Math.Max(0.0, (double)(count - i) / release);

            // 基频 + 一点二次谐波，听起来不那么像纯蜂鸣器
            var v = Math.Sin(2 * Math.PI * freqHz * t) * 0.8
                  + Math.Sin(2 * Math.PI * freqHz * 2 * t) * 0.2;

            var s = (short)(v * env * 0.30 * short.MaxValue);
            pcm[startSample * 2] = (byte)(s & 0xFF);
            pcm[startSample * 2 + 1] = (byte)((s >> 8) & 0xFF);
        }

        return startSample;
    }

    private static int WriteSilence(byte[] pcm, int startSample, int totalSamples, int sampleRate, double seconds)
    {
        var count = (int)(seconds * sampleRate);
        for (var i = 0; i < count && startSample < totalSamples; i++, startSample++)
        {
            pcm[startSample * 2] = 0;
            pcm[startSample * 2 + 1] = 0;
        }

        return startSample;
    }
}
