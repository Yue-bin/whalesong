using System;
using System.Diagnostics;
using NAudio.CoreAudioApi;

namespace WhaleSongPrototype.Audio;

/// <summary>
/// 音频会话诊断。
///
/// 存在的理由：OOPZ 的「更多音源」列表不是它自己发明的东西，它枚举的就是
/// Windows 的音频会话（IAudioSessionManager2）。我们的进程没出现在列表里，
/// 就得先把「会话到底存不存在、在哪个设备上、叫什么名字」摆到日志里，而不是猜。
///
/// 实测结论（2026-12-14，本机）：
///   · 只枚举「当前默认渲染设备」得到 8 个会话，而 OOPZ 的列表有 13 项以上
///     → OOPZ 扫的比单个默认设备更宽，所以这里也把所有活动渲染设备都扫一遍
///   · Steam / OOPZ / foobar2000 的 DisplayName 都是空字符串，但它们都能出现在
///     OOPZ 的列表里 → 空显示名**不是**被跳过的原因，OOPZ 自己会回退到进程名
///
/// 顺便做一件正事：给自己的会话显式设置显示名，让它在列表里可辨认。
/// </summary>
internal static class AudioSessionDiagnostics
{
    public static void DumpAndName(string desiredDisplayName)
    {
        MMDeviceCollection? devices = null;
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);

            for (var d = 0; d < devices.Count; d++)
            {
                var device = devices[d];
                DumpDevice(device, desiredDisplayName);
            }
        }
        catch (Exception ex)
        {
            StartupLog.Write("[warn] 枚举音频会话失败", ex);
        }
        finally
        {
            devices?.Dispose();
        }
    }

    private static void DumpDevice(MMDevice device, string desiredDisplayName)
    {
        try
        {
            var manager = device.AudioSessionManager;
            manager.RefreshSessions();
            var sessions = manager.Sessions;

            StartupLog.Write($"--- 渲染设备 [{device.FriendlyName}]：{sessions.Count} 个会话 ---");

            for (var i = 0; i < sessions.Count; i++)
            {
                var session = sessions[i];

                uint pid = 0;
                string procName;
                try { pid = session.GetProcessID; } catch (Exception) { /* 系统会话可能取不到 */ }
                try { procName = pid == 0 ? "-" : Process.GetProcessById((int)pid).ProcessName; }
                catch (Exception) { procName = "?"; }

                StartupLog.Write(
                    $"  [{i}] pid={pid} proc={procName} state={session.State} " +
                    $"display=[{session.DisplayName}] system={session.IsSystemSoundsSession}");

                if (pid != Environment.ProcessId || string.IsNullOrEmpty(desiredDisplayName)) continue;

                StartupLog.Write("      ^ 这是本进程的会话");
                try
                {
                    session.DisplayName = desiredDisplayName;
                    StartupLog.Write($"      ^ DisplayName 设为 [{desiredDisplayName}]，回读=[{session.DisplayName}]");
                }
                catch (Exception ex)
                {
                    StartupLog.Write("      ^ 设置 DisplayName 失败", ex);
                }
            }
        }
        catch (Exception ex)
        {
            StartupLog.Write($"[warn] 枚举设备 [{device.FriendlyName}] 的会话失败", ex);
        }
    }
}
