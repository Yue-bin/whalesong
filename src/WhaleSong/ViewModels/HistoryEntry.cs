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
    decimal CostYuan)
{
    public string CharsText => $"{BillingChars:N0} 字";

    public string CostText => $"¥{CostYuan:F4}";
}
