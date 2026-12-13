using System;
using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using WhaleSong.ViewModels;

namespace WhaleSong;

/// <summary>
/// 给定一个 ViewModel，按命名约定（<c>FooViewModel</c> → <c>FooView</c>）返回对应的 View。
///
/// ⚠️ 这条路径依赖反射。本项目计划做 AOT/裁剪，届时它会被裁掉：
/// 要么给这里补 TrimmerRootDescriptor，要么改成显式的 ViewModel→View 注册表。
/// 保留 <see cref="RequiresUnreferencedCodeAttribute"/> 就是为了让 AOT 那一轮
/// 有一个明确的待办标记，而不是运行期才发现空白页。
/// </summary>
[RequiresUnreferencedCode(
    "默认的 ViewLocator 实现依赖反射，裁剪后可能失效。",
    Url = "https://docs.avaloniaui.net/docs/concepts/view-locator")]
public class ViewLocator : IDataTemplate
{
    public Control? Build(object? param)
    {
        if (param is null) return null;

        var name = param.GetType().FullName!.Replace("ViewModel", "View", StringComparison.Ordinal);
        var type = Type.GetType(name);

        return type is null
            ? new TextBlock { Text = "Not Found: " + name }
            : (Control)Activator.CreateInstance(type)!;
    }

    public bool Match(object? data) => data is ViewModelBase;
}
