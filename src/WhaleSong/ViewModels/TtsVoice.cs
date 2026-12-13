namespace WhaleSong.ViewModels;

/// <summary>
/// DeepSeek TTS 只有两个音色，没有自定义音色，也没有语速参数。
/// 这两条是硬限制，UI 上不该留位置。
/// </summary>
public sealed record TtsVoice(string Id, string DisplayName);
