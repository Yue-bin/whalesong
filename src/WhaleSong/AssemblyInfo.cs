using System.Runtime.Versioning;

// 本项目只支持 Windows：音频栈（WASAPI / MMDevice）与 OOPZ 都是 Windows-only。
// 在程序集级别声明比逐个方法加特性更诚实，也让 CA1416 保持有意义而不是被屏蔽。
[assembly: SupportedOSPlatform("windows")]
