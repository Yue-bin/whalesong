namespace WhaleSong.ViewModels;

/// <summary>
/// DeepSeek TTS 音色。
///
/// 只有 Id 与两字名（海星 / 暗潮）—— 之前还带「· 女声」这类说明，
/// 但下拉列表的文字会把控件撑宽，用户要求去掉性别说明、只留两字名。
/// </summary>
public sealed record TtsVoice(string Id, string Name);
