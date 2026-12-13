using System;
using System.IO;
using System.Text;

namespace WhaleSongPrototype;

/// <summary>
/// 极简启动日志。唯一目的：启动失败时能知道自己死在哪一行，而不是靠猜。
/// 正式版会用正规的 ILogger，原型阶段不值得引依赖。
/// </summary>
internal static class StartupLog
{
    private const int MaxEntries = 200;

    private static readonly object Gate = new();
    private static readonly string LogPath = Path.Combine(AppContext.BaseDirectory, "startup.log");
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
                    sb.AppendLine().Append("    ---> inner: ").Append(ex.InnerException.GetType().FullName)
                      .Append(": ").Append(ex.InnerException.Message);
            }

            try
            {
                File.AppendAllText(LogPath, sb.ToString() + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
                // 日志本身写不进去就算了，绝不能因为日志把程序搞崩
            }
        }
    }
}
