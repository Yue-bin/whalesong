namespace WhaleSong.ViewModels;

/// <summary>
/// DeepSeek TTS 音色。
///
/// - <see cref="Name"/>：两字短名，收起态的选择框**只显示它**（宽度就按两字定；
///   官方以后再加音色名字也都是两个字，不用再改布局）。
/// - <see cref="DisplayName"/>：带性别说明，用于下拉列表里区分。
/// </summary>
public sealed record TtsVoice(string Id, string Name, string DisplayName);
