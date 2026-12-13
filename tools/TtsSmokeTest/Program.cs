using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using WhaleSong.Tts;

namespace WhaleSong.SmokeTest;

internal static class Program
{
    private const int SampleRate = 24000;   // 官方 pcm：24kHz
    private const int BytesPerSample = 2;   // 16-bit 单声道

    private static async Task<int> Main()
    {
        var apiKey = Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            Console.Error.WriteLine("请先设置环境变量 DEEPSEEK_API_KEY");
            return 1;
        }

        var failures = 0;

        // ---------- 1. 计费字符估算（纯本地，不联网，不花钱）----------
        Console.WriteLine("=== 1. 计费字符规则（汉字算 2，其余算 1）===");
        (string Text, int Expected)[] cases =
        [
            ("你好", 4),                 // 2 个汉字 × 2
            ("我马上到", 8),              // 3 个汉字 × 2
            ("Hello", 5),                // 5 个英文字母
            ("你好, world!", 4 + 8),      // 2 汉字(4) + ", world!"(8)
            ("", 0),
        ];

        foreach (var (text, expected) in cases)
        {
            var actual = BillingEstimator.CountBillingChars(text);
            var ok = actual == expected;
            if (!ok) failures++;
            Console.WriteLine($"  {(ok ? "OK  " : "FAIL")} \"{text}\" -> {actual}（期望 {expected}）");
        }

        // 折扣价下的单个汉字成本，供人工核对量级
        var perHan = BillingEstimator.EstimateYuan(2, BillingEstimator.DiscountedYuanPerTenThousandChars);
        Console.WriteLine($"  参考：一个汉字 ≈ ¥{perHan:F6}（折扣价）");

        // ---------- 2. 真实合成 ----------
        Console.WriteLine();
        Console.WriteLine("=== 2. 真实合成（stella）===");

        using var client = new DeepSeekTtsClient(() => apiKey);
        const string sampleText = "你好，我是鲸歌。这是一次接口连通性测试，如果你听到这句话，说明整条链路已经打通。";

        try
        {
            var stopwatch = Stopwatch.StartNew();
            var pcm = await client.SynthesizePcmAsync(sampleText, "stella", CancellationToken.None);
            stopwatch.Stop();

            var seconds = pcm.Length / (double)(SampleRate * BytesPerSample);
            Console.WriteLine($"  OK   收到 {pcm.Length:N0} 字节 PCM");
            Console.WriteLine($"       时长 ≈ {seconds:F2} 秒，耗时 {stopwatch.ElapsedMilliseconds} ms");
            Console.WriteLine($"       计费字符 {BillingEstimator.CountBillingChars(sampleText)}，" +
                              $"预估 ¥{BillingEstimator.EstimateYuan(BillingEstimator.CountBillingChars(sampleText), BillingEstimator.DiscountedYuanPerTenThousandChars):F6}");

            if (pcm.Length % BytesPerSample != 0)
            {
                Console.WriteLine("  FAIL 字节数不是偶数，不是完整的 16 位采样帧");
                failures++;
            }

            if (seconds < 0.5)
            {
                Console.WriteLine("  WARN 音频短于 0.5 秒，可能不是完整结果");
            }

            // 包一层 WAV 头，方便人耳确认（原始 PCM 双击是放不出来的）
            var outDir = Path.Combine(FindRepoRoot(), "artifacts");
            Directory.CreateDirectory(outDir);
            var wavPath = Path.Combine(outDir, "tts-smoke.wav");
            WriteWav(wavPath, pcm);
            Console.WriteLine($"       已写出 {wavPath}（可直接双击试听）");
        }
        catch (Exception ex)
        {
            failures++;
            Console.WriteLine($"  FAIL {ex.GetType().Name}: {ex.Message}");
        }

        // ---------- 3. 错误码映射 ----------
        Console.WriteLine();
        Console.WriteLine("=== 3. 错误处理（故意用无效 Key，期望被映射成 401）===");

        try
        {
            await clientWithBadKey().SynthesizePcmAsync("测试", "stella", CancellationToken.None);
            Console.WriteLine("  FAIL 无效 Key 竟然成功了");
            failures++;
        }
        catch (TtsException ex)
        {
            var ok = ex.StatusCode == 401;
            if (!ok) failures++;
            Console.WriteLine($"  {(ok ? "OK  " : "FAIL")} StatusCode={ex.StatusCode} IsTransient={ex.IsTransient}");
            Console.WriteLine($"       消息：{ex.Message}");
        }
        catch (Exception ex)
        {
            failures++;
            Console.WriteLine($"  FAIL 抛出了非 TtsException：{ex.GetType().Name}: {ex.Message}");
        }

        Console.WriteLine();
        Console.WriteLine(failures == 0 ? "=== 全部通过 ===" : $"=== 有 {failures} 项失败 ===");
        return failures == 0 ? 0 : 2;

        static DeepSeekTtsClient clientWithBadKey() => new(() => "sk-invalid-key-for-error-path-test");
    }

    /// <summary>把裸 PCM 包成 44 字节头的 WAV，方便试听。</summary>
    private static void WriteWav(string path, byte[] pcm)
    {
        const short channels = 1;
        const short bitsPerSample = 16;
        var byteRate = SampleRate * channels * bitsPerSample / 8;
        const short blockAlign = channels * bitsPerSample / 8;

        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);

        writer.Write("RIFF"u8);
        writer.Write(36 + pcm.Length);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);                 // fmt 块大小
        writer.Write((short)1);           // PCM
        writer.Write(channels);
        writer.Write(SampleRate);
        writer.Write(byteRate);
        writer.Write(blockAlign);
        writer.Write(bitsPerSample);
        writer.Write("data"u8);
        writer.Write(pcm.Length);
        writer.Write(pcm);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CHANGELOG.md")))
            dir = dir.Parent;

        return dir?.FullName ?? AppContext.BaseDirectory;
    }
}
