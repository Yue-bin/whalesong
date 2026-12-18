using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using WhaleSong.Tests.Ui;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>
/// 面板文字的行为：右下角计费字段（发之前预估、发完实际）、状态文字（不重复合成器名）。
/// </summary>
public sealed class PanelTextTests
{
    [AvaloniaFact]
    public async Task BillingText_ShowsEstimateBeforeSend_AndActualAfter()
    {
        using var ctx = new UiTestContext();
        var vm = ctx.ViewModel;

        vm.Input = "你好";
        Assert.StartsWith("本次 ≈¥", vm.BillingText);

        await vm.SendCommand.ExecuteAsync(null);

        Assert.StartsWith("本次 ¥", vm.BillingText);
        Assert.DoesNotContain("≈", vm.BillingText);
    }

    [AvaloniaFact]
    public async Task StatusText_DoesNotRepeatSynthesizerName()
    {
        using var ctx = new UiTestContext();
        var vm = ctx.ViewModel;

        await vm.StartAudioAsync();

        Assert.Contains("音频会话已开", vm.StatusText);
        Assert.DoesNotContain("Fake TTS", vm.StatusText);
    }
}
