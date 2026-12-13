using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using WhaleSong.Diagnostics;

namespace WhaleSong.Persistence;

/// <summary>
/// 应用状态的存取：历史记录与置顶。
///
/// 与缓存一样是**故障软降级**的：读不出来就用空状态、写不进去就只打日志，
/// 绝不因为持久化失败把播报流程打断。
///
/// 文件位置：<c>%LOCALAPPDATA%\WhaleSong\state.json</c>。
/// 用 LocalApplicationData 而不是漫游目录，与缓存保持一致。
/// </summary>
public sealed class StateStore
{
    /// <summary>历史只保留最近这么多条，避免文件无限长大。</summary>
    public const int MaxHistoryRecords = 200;

    private readonly string _path;

    public StateStore(string path)
    {
        _path = path;
    }

    public static StateStore CreateDefault()
        => new(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WhaleSong",
            "state.json"));

    public string FilePath => _path;

    public AppState Load()
    {
        if (!File.Exists(_path)) return new AppState();

        try
        {
            var json = File.ReadAllText(_path);
            var state = JsonSerializer.Deserialize(json, AppStateJsonContext.Default.AppState);
            if (state is null) return new AppState();

            // 防御性整理：坏数据不该让界面挂掉
            state.History = state.History
                .Where(r => !string.IsNullOrWhiteSpace(r.Text))
                .OrderByDescending(r => r.TimestampUtc)
                .Take(MaxHistoryRecords)
                .ToList();

            state.Pins = state.Pins
                .Where(p => !string.IsNullOrWhiteSpace(p.Text))
                .OrderByDescending(p => p.PinnedUtc)
                .ToList();

            return state;
        }
        catch (Exception ex)
        {
            StartupLog.Write("[warn] 读取状态文件失败，将使用空状态", ex);
            return new AppState();
        }
    }

    /// <summary>原子写入：先写临时文件再替换。</summary>
    public void Save(AppState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        try
        {
            state.History = state.History
                .OrderByDescending(r => r.TimestampUtc)
                .Take(MaxHistoryRecords)
                .ToList();

            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            var json = JsonSerializer.Serialize(state, AppStateJsonContext.Default.AppState);
            var temp = _path + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, _path, overwrite: true);
        }
        catch (Exception ex)
        {
            StartupLog.Write("[warn] 保存状态文件失败", ex);
        }
    }
}
