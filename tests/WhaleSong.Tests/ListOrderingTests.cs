using System;
using System.Collections.Generic;
using System.Linq;
using WhaleSong.Persistence;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>
/// 列表排序规则：置顶在前、按最近置顶倒序；其余按时间倒序；不重复出现。
/// 这是用户直接看到的顺序，属于行为契约。
/// </summary>
public sealed class ListOrderingTests
{
    private static HistoryRecord H(string text, string voice, int minute)
        => new()
        {
            Text = text,
            VoiceId = voice,
            VoiceDisplayName = voice,
            TimestampUtc = new DateTimeOffset(2026, 12, 14, 12, minute, 0, TimeSpan.Zero),
            BillingChars = text.Length * 2,
            Time = $"12:{minute:00}:00",
        };

    private static PinRecord P(string text, string voice, int minute)
        => new()
        {
            Text = text,
            VoiceId = voice,
            VoiceDisplayName = voice,
            BillingChars = text.Length * 2,
            PinnedUtc = new DateTimeOffset(2026, 12, 14, 12, minute, 0, TimeSpan.Zero),
        };

    [Fact]
    public void Merge_PlacesPinsBeforeUnpinned()
    {
        var history = new[] { H("甲", "stella", 1), H("乙", "stella", 2) };
        var pins = new[] { P("乙", "stella", 5) };

        var merged = ListOrdering.Merge(history, pins);

        Assert.Equal("乙", merged[0].History.Text);
        Assert.NotNull(merged[0].Pin);
        Assert.Equal("甲", merged[1].History.Text);
        Assert.Null(merged[1].Pin);
    }

    [Fact]
    public void Merge_OrdersPinsByMostRecentlyPinned()
    {
        var history = new[] { H("甲", "stella", 1), H("乙", "stella", 2), H("丙", "stella", 3) };
        var pins = new[] { P("甲", "stella", 10), P("丙", "stella", 20) };

        var merged = ListOrdering.Merge(history, pins);

        Assert.Equal("丙", merged[0].History.Text); // 20 分置顶，更新
        Assert.Equal("甲", merged[1].History.Text); // 10 分置顶
        Assert.Equal("乙", merged[2].History.Text); // 未置顶
    }

    [Fact]
    public void Merge_OrdersUnpinnedByTimestampDescending()
    {
        var history = new[] { H("一", "stella", 1), H("二", "stella", 9), H("三", "stella", 5) };

        var merged = ListOrdering.Merge(history, []);

        Assert.Equal(["二", "三", "一"], merged.Select(m => m.History.Text));
    }

    [Fact]
    public void Merge_DoesNotDuplicateAPinnedRecordThatIsAlsoInHistory()
    {
        var history = new[] { H("甲", "stella", 1) };
        var pins = new[] { P("甲", "stella", 5) };

        var merged = ListOrdering.Merge(history, pins);

        Assert.Single(merged);
        Assert.NotNull(merged[0].Pin);
    }

    /// <summary>置顶的条目可能早已滚出历史（上限 200 条），仍应显示出来。</summary>
    [Fact]
    public void Merge_KeepsPinnedRecordsEvenWhenHistoryWasTrimmed()
    {
        var pins = new[] { P("很久以前置顶的", "tide", 1) };

        var merged = ListOrdering.Merge([], pins);

        Assert.Single(merged);
        Assert.Equal("很久以前置顶的", merged[0].History.Text);
        Assert.Equal("tide", merged[0].History.VoiceId);
        Assert.NotNull(merged[0].Pin);
    }

    /// <summary>同一句话两个音色是两条独立记录，置顶也各自独立。</summary>
    [Fact]
    public void Merge_TreatsSameTextWithDifferentVoiceAsSeparatePins()
    {
        var history = new[] { H("同一句", "stella", 1), H("同一句", "tide", 2) };
        var pins = new[] { P("同一句", "tide", 5) };

        var merged = ListOrdering.Merge(history, pins);

        Assert.Equal(2, merged.Count);
        Assert.Equal("tide", merged[0].History.VoiceId);
        Assert.NotNull(merged[0].Pin);
        Assert.Equal("stella", merged[1].History.VoiceId);
        Assert.Null(merged[1].Pin);
    }

    [Fact]
    public void PairKey_DistinguishesVoice()
    {
        Assert.NotEqual(ListOrdering.PairKey("同一句", "stella"), ListOrdering.PairKey("同一句", "tide"));
        Assert.Equal(ListOrdering.PairKey("同一句", "stella"), ListOrdering.PairKey("同一句", "stella"));
    }

    [Fact]
    public void Merge_OnEmptyInputs_ReturnsEmpty()
    {
        Assert.Empty(ListOrdering.Merge([], []));
    }
}
