namespace WhaleSongPrototype.ViewModels;

/// <summary>DeepSeek TTS 只有两个音色，且没有自定义音色、没有语速参数。</summary>
public sealed record TtsVoice(string Id, string DisplayName);
