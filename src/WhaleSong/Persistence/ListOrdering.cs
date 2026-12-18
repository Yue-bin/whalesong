using System;
using System.Collections.Generic;
using System.Linq;
using WhaleSong.Persistence;

namespace WhaleSong.Persistence;

/// <summary>
/// 列表排序规则（纯函数，便于单测）。
///
/// 用户拍板的形态：**不分组**，置顶的排到最上方，按最近置顶时间倒序；
/// 未置顶的按时间倒序跟在后面。置顶不限条数，且**不参与缓存淘汰**。
/// </summary>
public static class ListOrdering
{
    /// <summary>把置顶与历史合成一条最终展示序列。</summary>
    public static List<(HistoryRecord History, PinRecord? Pin)> Merge(
        IEnumerable<HistoryRecord> history,
        IEnumerable<PinRecord> pins)
    {
        var pinsByKey = pins.ToDictionary(k => PairKey(k.Text, k.VoiceId), StringComparer.Ordinal);
        var result = new List<(HistoryRecord, PinRecord?)>();

        // 1) 置顶在前，按最近置顶时间倒序。
        //    置顶条目可能早已滚出历史（历史上限 200 条），所以以置顶记录为准补一条空壳历史。
        var historyByKey = history
            .GroupBy(h => PairKey(h.Text, h.VoiceId), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        foreach (var pin in pins.OrderByDescending(p => p.PinnedUtc))
        {
            var key = PairKey(pin.Text, pin.VoiceId);
            if (historyByKey.TryGetValue(key, out var row))
            {
                result.Add((row, pin));
            }
            else
            {
                // 只在置顶里存在：造一条最小记录用于展示
                result.Add((new HistoryRecord
                {
                    Text = pin.Text,
                    VoiceId = pin.VoiceId,
                    VoiceDisplayName = pin.VoiceDisplayName,
                    BillingChars = pin.BillingChars,
                    TimestampUtc = pin.PinnedUtc,
                }, pin));
            }
        }

        // 2) 其余历史按时间倒序；同一 (文本, 音色) 只显示最新一条
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var record in history.OrderByDescending(h => h.TimestampUtc))
        {
            var key = PairKey(record.Text, record.VoiceId);
            if (pinsByKey.ContainsKey(key)) continue; // 已作为置顶出现过
            if (!seen.Add(key)) continue;              // 重复内容不重复出现
            result.Add((record, null));
        }

        return result;
    }

    /// <summary>
    /// 同一 (文本, 音色) 只保留最新一条，按时间倒序返回。
    ///
    /// 历史是「说过的话」清单，不是调用流水账 —— 同一句反复说只留一条（用户要求）。
    /// 存放在 StateStore.Load / Save 与展示前的合并里都走这个函数，保证各层口径一致。
    /// </summary>
    public static List<HistoryRecord> DistinctByPair(IEnumerable<HistoryRecord> history)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<HistoryRecord>();

        foreach (var record in history.OrderByDescending(h => h.TimestampUtc))
        {
            if (seen.Add(PairKey(record.Text, record.VoiceId))) result.Add(record);
        }

        return result;
    }

    /// <summary>置顶的配对键：文本 + 音色。</summary>
    public static string PairKey(string text, string voiceId) => text + "\u001F" + voiceId;
}
