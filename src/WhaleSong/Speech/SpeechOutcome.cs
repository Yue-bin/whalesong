namespace WhaleSong.Speech;

/// <summary>一次播报的结果。</summary>
/// <param name="CacheHit">是否命中了磁盘缓存（命中即未产生新费用）。</param>
/// <param name="CostYuan">本次实际产生的估算费用；命中缓存时为 0。</param>
/// <param name="AudioBytes">本次交给播放层的 PCM 字节数。</param>
public readonly record struct SpeechOutcome(bool CacheHit, decimal CostYuan, int AudioBytes);
