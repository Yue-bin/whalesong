namespace WhaleSong.ViewModels;

/// <summary>
/// 一条「说过的话」。
///
/// 音色是每条各自记录的，不是全局的 —— 同一句话换音色重说会产生两条独立记录，
/// 因为缓存与计费的 key 里都包含音色。
/// </summary>
public sealed record HistoryEntry(
    string Time,
    string Text,
    string VoiceDisplayName,
    string VoiceId,
    int BillingChars,
    decimal CostYuan,
    bool CacheHit,
    bool Cancelled)
{
    public string CharsText => $"{BillingChars:N0} 字";

    /// <summary>命中缓存的那条费用恒为 0；仍显示出来而不是留空白，免得看起来像没算。</summary>
    public string CostText => $"¥{CostYuan:F4}";
}
