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

    // 防重入。写日志的过程中本身可能抛异常（例如静态初始化还没把 LogPath 赋值完），
    // 而 Program.Main 注册的 FirstChanceException 钩子会立刻回调进来 ——
    // 不设防就是「异常 → 写日志 → 又抛异常 → 又写日志」的无限递归，直到栈溢出。
    // 实测 Release 构建就是这么挂的：栈溢出，进程卡约 25 秒后以 0xC00000FD 退出。
    [ThreadStatic]
    private static bool _writing;

    public static string Path_ => LogPath;

    public static void Write(string message, Exception? ex = null)
    {
        if (_writing) return;
        _writing = true;

        try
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
        finally
        {
            _writing = false;
        }
    }

    /// <summary>
    /// 找第一个真正可写的日志位置。
    ///
    /// 原先 Release 写死 %LOCALAPPDATA%\WhaleSong，但实测该目录在某些环境下不可写，
    /// 而 Write() 里的异常是被吞掉的 —— 于是 Release 出事时**一个字节的日志都没有**，
    /// 排查只能靠猜。所以这里也要探测并回退。
    ///
    /// 注意：这里刻意不依赖 <c>AppPaths</c>。AppPaths 初始化时会调 StartupLog.Write，
    /// 如果 StartupLog 的静态构造再反向调用 AppPaths，就会形成类型初始化循环。
    /// </summary>
    private static string ResolvePath()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WhaleSong"),
            AppContext.BaseDirectory,
            Path.Combine(Path.GetTempPath(), "WhaleSong"),
        };

        foreach (var dir in candidates)
        {
            try
            {
                Directory.CreateDirectory(dir);
                var path = Path.Combine(dir, "startup.log");

                // 光是「能建目录」不够：实际以追加方式打开一次，确认可写
                using (new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                {
                }

                return path;
            }
            catch
            {
                // 换下一个候选
            }
        }

        // 全部不可写：返回一个必然失败的路径，Write 里会安静地吞掉
        return Path.Combine(Path.GetTempPath(), "WhaleSong", "startup.log");
    }
}
