using System;
using System.Threading;
using System.Threading.Tasks;

namespace WhaleSong.Tts;

/// <summary>
/// 按「当前有没有 API Key」自动在真实接口与本地占位音之间切换。
///
/// 存在的理由：Key 是可以在设置界面里随时填/清的，如果启动时就把实现定死，
/// 用户填完 Key 必须重启才生效 —— 那是很糟的体验。
/// 这里每次请求都问一次 Key，切换是即时的。
/// </summary>
public sealed class FallbackTtsClient : ITtsClient, IDisposable
{
    private readonly Func<string?> _apiKeyAccessor;
    private readonly DeepSeekTtsClient _deepSeek;
    private readonly ToneTtsClient _tone;

    public FallbackTtsClient(Func<string?> apiKeyAccessor, int toneSampleRate)
    {
        _apiKeyAccessor = apiKeyAccessor;
        _deepSeek = new DeepSeekTtsClient(apiKeyAccessor);
        _tone = new ToneTtsClient(toneSampleRate);
    }

    private bool HasKey => !string.IsNullOrWhiteSpace(_apiKeyAccessor());

    private ITtsClient Active => HasKey ? _deepSeek : _tone;

    public string DisplayName => Active.DisplayName;

    // 这两个属性必须跟着 Active 走：配好 Key 的瞬间，缓存身份与计费状态都要跟着变。
    // 否则「没 Key 时缓存的占位音」会被「有 Key 之后的请求」命中（实测踩过）。
    public string CacheIdentity => Active.CacheIdentity;

    public bool IncursCost => Active.IncursCost;

    public Task<byte[]> SynthesizePcmAsync(string text, string voiceId, CancellationToken cancellationToken)
        => Active.SynthesizePcmAsync(text, voiceId, cancellationToken);

    public void Dispose() => _deepSeek.Dispose();
}
