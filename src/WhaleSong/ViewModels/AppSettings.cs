using CommunityToolkit.Mvvm.ComponentModel;
using WhaleSong.Tts;

namespace WhaleSong.ViewModels;

/// <summary>
/// 可持久化的用户设置。刻意做成普通对象而不是直接塞进 ViewModel：
/// 它需要被主窗口与设置窗口共享，并且要能整体存进 state.json。
/// </summary>
public sealed partial class AppSettings : ObservableObject
{
    /// <summary>true = 按折扣价 1.5 元/万字；false = 按刊例价 3.0 元/万字。</summary>
    [ObservableProperty]
    public partial bool UseDiscountedPrice { get; set; } = true;

    [ObservableProperty]
    public partial string DefaultVoiceId { get; set; } = "stella";

    /// <summary>当前计价口径（元 / 10,000 计费字符）。</summary>
    public decimal YuanPerTenThousandChars => UseDiscountedPrice
        ? BillingEstimator.DiscountedYuanPerTenThousandChars
        : BillingEstimator.ListYuanPerTenThousandChars;
}
