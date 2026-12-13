namespace WhaleSongPrototype.ViewModels;

/// <summary>一条「说过的话」。原型阶段不做持久化，全在内存里。</summary>
public sealed record HistoryEntry(
    string Time,
    string Text,
    string Voice,
    int BillingChars,
    decimal CostYuan)
{
    public string CharsText => $"{BillingChars:N0} 字";

    public string CostText => $"¥{CostYuan:F4}";
}
