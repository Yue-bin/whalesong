using System;
using System.IO;
using System.Text;

namespace WhaleSong.Diagnostics;

/// <summary>
/// 极简启动日志。唯一目的：启动失败时能知道自己死在哪一行，而不是靠猜。
///
/// Debug 构建写到 exe 同目录（方便开发时随手看）；
/// Release 构建写 %LOCALAPPDATA%\WhaleSong\，因为程序可能装在 Program Files 下没有写权限。
/// 正式版应当换成正规的 ILogger，这个类只是不想为了日志引一个依赖。
/// </summary>
internal static class StartupLog
{
    private const int MaxEntries = 300;

    private static readonly object Gate = new();
    private static readonly string LogPath = ResolvePath();
    private static int _count;

    public static string Path_ => LogPath;

    public static void Write(string message, Exception? ex = null)
    {
        lock (Gate)
        {
            if (_count >= MaxEntries) return;
            _count++;

            var sb = new StringBuilder();
            sb.Append(DateTime.Now.ToString("HH:mm:ss.fff")).Append("  ").Append(message);

            if (ex is not null)
            {
                sb.AppendLine();
                sb.Append("    ").Append(ex.GetType().FullName).Append(": ").Append(ex.Message);

                if (!string.IsNullOrWhiteSpace(ex.StackTrace))
                {
                    foreach (var line in ex.StackTrace.Split('\n'))
                        sb.AppendLine().Append("      ").Append(line.Trim());
                }

                if (ex.InnerException is not null)
                {
                    sb.AppendLine()
                      .Append("    ---> inner: ").Append(ex.InnerException.GetType().FullName)
                      .Append(": ").Append(ex.InnerException.Message);
                }
            }

            try
            {
                File.AppendAllText(LogPath, sb.ToString() + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
                // 日志写不进去就算了，绝不能因为日志把程序搞崩
            }
        }
    }

    private static string ResolvePath()
    {
#if DEBUG
        return Path.Combine(AppContext.BaseDirectory, "startup.log");
#else
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WhaleSong");
        try { Directory.CreateDirectory(dir); } catch { /* 交给下面的回退 */ }
        return Path.Combine(dir, "startup.log");
#endif
    }
}
