using WhaleSong.Views;
using Xunit;

namespace WhaleSong.Tests;

/// <summary>
/// 多行粘贴的文本规范化（纯函数）。
/// 默认的 TextBox 会在第一个换行处截断，所以粘贴时要先折成单行。
/// </summary>
public sealed class PasteNormalizationTests
{
    [Theory]
    [InlineData("第一行\n第二行", "第一行 第二行")]
    [InlineData("第一行\r\n第二行", "第一行 第二行")]
    [InlineData("a\rb", "a b")]
    [InlineData("a\n\nb", "a b")]
    [InlineData("a\n   b", "a b")]      // 换行后的缩进也吃掉
    [InlineData("a   \nb", "a b")]      // 换行前的空白也吃掉
    [InlineData("单行", "单行")]
    [InlineData("", "")]
    public void LineBreaks_CollapseToSingleSpace(string input, string expected)
    {
        Assert.Equal(expected, MainWindow.NormalizePastedText(input));
    }
}
