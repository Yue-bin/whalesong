using System;
using System.IO;
using System.Linq;
using WhaleSong.Persistence;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>状态文件的存取：往返、缺文件、损坏文件、上限截断、不可写降级。</summary>
public sealed class StateStoreTests : IDisposable
{
    private readonly string _dir;

    public StateStoreTests() => _dir = TestPaths.CreateTempDirectory("state");

    public void Dispose() => TestPaths.TryDelete(_dir);

    private string Path_ => System.IO.Path.Combine(_dir, "state.json");

    private static HistoryRecord H(string text, int minute = 0) => new()
    {
        Text = text,
        VoiceId = "stella",
        VoiceDisplayName = "海星 · 女声",
        BillingChars = 4,
        CostYuan = 0.0006m,
        TimestampUtc = new DateTimeOffset(2026, 12, 14, 12, minute, 0, TimeSpan.Zero),
        Time = "12:00:00",
    };

    private static PinRecord P(string text, int minute = 0) => new()
    {
        Text = text,
        VoiceId = "stella",
        VoiceDisplayName = "海星 · 女声",
        BillingChars = 4,
        PinnedUtc = new DateTimeOffset(2026, 12, 14, 12, minute, 0, TimeSpan.Zero),
    };

    [Fact]
    public void SaveThenLoad_RoundTripsHistoryAndPins()
    {
        var store = new StateStore(Path_);
        store.Save(new AppState
        {
            History = [H("甲")],
            Pins = [P("甲")],
        });

        var loaded = store.Load();

        Assert.Single(loaded.History);
        Assert.Equal("甲", loaded.History[0].Text);
        Assert.Equal(0.0006m, loaded.History[0].CostYuan);
        Assert.Single(loaded.Pins);
        Assert.Equal("甲", loaded.Pins[0].Text);
    }

    [Fact]
    public void Load_MissingFile_ReturnsEmptyState()
    {
        var loaded = new StateStore(Path_).Load();

        Assert.Empty(loaded.History);
        Assert.Empty(loaded.Pins);
    }

    [Fact]
    public void Load_CorruptFile_ReturnsEmptyStateWithoutThrowing()
    {
        File.WriteAllText(Path_, "{ 这不是合法 JSON ");

        var loaded = new StateStore(Path_).Load();

        Assert.Empty(loaded.History);
    }

    [Fact]
    public void Save_TrimsHistoryToLimit()
    {
        var store = new StateStore(Path_);
        var many = Enumerable.Range(0, StateStore.MaxHistoryRecords + 50)
            .Select(i => H("第" + i + "条", minute: i % 60))
            .ToList();

        store.Save(new AppState { History = many });

        var loaded = store.Load();
        Assert.Equal(StateStore.MaxHistoryRecords, loaded.History.Count);
    }

    [Fact]
    public void Save_OrdersHistoryByTimeDescending()
    {
        var store = new StateStore(Path_);
        store.Save(new AppState { History = [H("早", 1), H("晚", 9)] });

        var loaded = store.Load();

        Assert.Equal("晚", loaded.History[0].Text);
    }

    [Fact]
    public void Save_ToUnwritablePath_DoesNotThrow()
    {
        // 用文件占住目录路径，制造「不可写」
        var blocker = System.IO.Path.Combine(_dir, "blocked");
        File.WriteAllText(blocker, "x");

        var store = new StateStore(System.IO.Path.Combine(blocker, "state.json"));

        var ex = Record.Exception(() => store.Save(new AppState { History = [H("甲")] }));
        Assert.Null(ex);
    }

    [Fact]
    public void Load_FiltersOutEmptyTexts()
    {
        var store = new StateStore(Path_);
        store.Save(new AppState { History = [H("甲"), H("")] });

        var loaded = store.Load();

        Assert.Single(loaded.History);
        Assert.Equal("甲", loaded.History[0].Text);
    }
}
