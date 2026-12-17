using System.Runtime.CompilerServices;
using System.Runtime.Versioning;

// 本项目只支持 Windows：音频栈（WASAPI / MMDevice）与 OOPZ 都是 Windows-only。
// 在程序集级别声明比逐个方法加特性更诚实，也让 CA1416 保持有意义而不是被屏蔽。
[assembly: SupportedOSPlatform("windows")]

// 测试要直接验证一些纯逻辑的内部辅助方法（例如「点击点是否落在交互控件里」）。
[assembly: InternalsVisibleTo("WhaleSong.Tests")]
