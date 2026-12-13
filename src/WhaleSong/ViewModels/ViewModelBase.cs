using CommunityToolkit.Mvvm.ComponentModel;

namespace WhaleSong.ViewModels;

/// <summary>
/// 所有 ViewModel 的基类。两个用途：
///   1. 统一 MVVM 基类，将来若换库只改这里
///   2. 给 <see cref="ViewLocator"/> 一个可用于 Match 的类型标记
/// </summary>
public abstract class ViewModelBase : ObservableObject
{
}
