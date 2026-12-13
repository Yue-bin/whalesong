using System;
using System.Diagnostics;
using NAudio.CoreAudioApi;
using WhaleSong.Diagnostics;

namespace WhaleSong.Audio;

/// <summary>
/// 音频会话诊断（仅 Debug 构建调用）。
///
/// 来历：OOPZ 的「更多音源」列表可以直接看，但它到底按什么枚举、我们的进程叫什么，
/// 都是黑盒。把 <c>IAudioSessionManager2</c> 里的东西抄进日志，
/// 才能判断「我们的渲染会话在不在、叫什么」，而不是靠猜。
///
/// 顺带做一件正事：给自己的会话显式设置显示名。
/// 默认显示名来自 exe 的 FileDescription，为空时可能是空字符串，
/// 那样在只按名字展示的列表里会很难辨认。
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
                DumpDevice(devices[d], desiredDisplayName);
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
