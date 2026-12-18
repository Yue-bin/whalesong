using System;
using Avalonia.Headless.XUnit;
using WhaleSong.Persistence;
using WhaleSong.Tests.Ui;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>
/// 历史列表的行为契约：
///   · 同一句 + 同一音色只保留一条（不是调用流水账）
///   · 点一下能填回输入框，并切回当时的音色
/// </summary>
public sealed class HistoryRowBehaviorTests
{
    private static HistoryRecord Record(string text, string voiceId, string voiceDisplayName, int minute)
        => new()
        {
            Text = text,
            VoiceId = voiceId,
            VoiceDisplayName = voiceDisplayName,
            BillingChars = text.Length * 2,
            TimestampUtc = new DateTimeOffset(2026, 12, 14, 12, minute, 0, TimeSpan.Zero),
        };

    [AvaloniaFact]
    public void FillFromHistory_PutsTextAndVoiceBackIntoInput()
    {
        using var ctx = new UiTestContext();
        var vm = ctx.ViewModel;

        vm.FillFromHistory(Record("你好，世界", "tide", "暗潮 · 男声", 1));

        Assert.Equal("你好，世界", vm.Input);
        Assert.Equal("tide", vm.SelectedVoice.Id);
    }

    [AvaloniaFact]
    public void AppendHistory_DropsOlderRecordWithSameTextAndVoice()
    {
        using var ctx = new UiTestContext();
        var vm = ctx.ViewModel;

        vm.AppendHistory(Record("重复", "stella", "海星 · 女声", 1));
        vm.AppendHistory(Record("重复", "stella", "海星 · 女声", 5));

        var row = Assert.Single(vm.Rows);
        Assert.Equal(5, row.Record.TimestampUtc.Minute); // 留最新的那条
    }

    [AvaloniaFact]
    public void AppendHistory_KeepsSameTextWithDifferentVoiceAsSeparateRows()
    {
        using var ctx = new UiTestContext();
        var vm = ctx.ViewModel;

        vm.AppendHistory(Record("同一句", "stella", "海星 · 女声", 1));
        vm.AppendHistory(Record("同一句", "tide", "暗潮 · 男声", 2));

        Assert.Equal(2, vm.Rows.Count);
    }
}
