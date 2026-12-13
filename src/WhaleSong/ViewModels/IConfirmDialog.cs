using System.Threading.Tasks;

namespace WhaleSong.ViewModels;

/// <summary>
/// 需要用户点头的确认。抽成接口是为了让 ViewModel 不直接摸窗口 ——
/// 也让它可以在测试里被替换成「永远确认」或「永远取消」。
/// </summary>
public interface IConfirmDialog
{
    /// <summary>返回 true 表示用户确认。</summary>
    Task<bool> ConfirmAsync(string title, string message);
}

/// <summary>
/// 无人值守场景（以及测试）用的实现：永远确认。
/// </summary>
public sealed class AlwaysConfirmDialog : IConfirmDialog
{
    public Task<bool> ConfirmAsync(string title, string message) => Task.FromResult(true);
}
