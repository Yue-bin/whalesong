using System;
using System.IO;

namespace WhaleSong.Tests;

/// <summary>
/// 测试用的临时目录。
///
/// 不用 <see cref="Path.GetTempPath"/>：本机它的取值是 <c>C:\TEMP</c>，
/// 而那个目录对进程不可写，实测直接抛 UnauthorizedAccessException。
/// 改为在测试程序自身目录（bin/…，已被 .gitignore 覆盖）下开一个 test-tmp。
/// </summary>
internal static class TestPaths
{
    public static string CreateTempDirectory(string prefix)
    {
        var root = Path.Combine(AppContext.BaseDirectory, "test-tmp");
        Directory.CreateDirectory(root);

        var dir = Path.Combine(root, prefix + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static void TryDelete(string directory)
    {
        try
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
        catch
        {
            // 清理失败不该让测试报红
        }
    }
}
