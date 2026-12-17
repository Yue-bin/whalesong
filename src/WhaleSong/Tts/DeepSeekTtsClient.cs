using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace WhaleSong.Tts;

/// <summary>
/// DeepSeek TTS 接口抛出的异常。带上 HTTP 状态码，便于上层分类处理
/// （429 并发超限可以重试，400 内容风险不该重试）。
/// </summary>
public sealed class TtsException(string message, int? statusCode = null, Exception? inner = null)
    : Exception(message, inner)
{
    public int? StatusCode { get; } = statusCode;

    /// <summary>值不值得原样重试。</summary>
    public bool IsTransient => StatusCode is 429 or 503 or 504 or null;
}

/// <summary>
/// 真实的 DeepSeek TTS 客户端。
///
/// 接口事实（官方文档 api-docs.deepseek.com/zh-cn/guides/tts）：
///   · <c>POST https://api.deepseek.com/v1/tools/tts</c>，JSON 请求体，响应体是流式音频
///   · <c>format: "pcm"</c> 返回 **24 kHz / 16 位 / 单声道** 原始 PCM（正是播放层要的格式）
///   · 身份：<c>Authorization: Bearer &lt;API Key&gt;</c>
///   · 单次上限 10,000 计费字符 / 64 KiB 请求体 / 30 分钟音频
///   · 错误码：400（无可朗读文本或内容审核失败）、429（并发超限）、503（繁忙）、504（超时）
///   · <b>不支持调节语速，也不支持中断后续传</b>——所以取消只会丢弃已收到的数据，
///     已经在服务端计费的部分不会退
/// </summary>
public sealed class DeepSeekTtsClient : ITtsClient, IDisposable
{
    private static readonly Uri Endpoint = new("https://api.deepseek.com/v1/tools/tts");

    /// <summary>官方请求体上限 64 KiB。「计费字符 10,000」是另一条独立限制。</summary>
    private const int MaxRequestBodyBytes = 64 * 1024;

    private readonly HttpClient _http;
    private readonly Func<string?> _apiKeyAccessor;

    public DeepSeekTtsClient(Func<string?> apiKeyAccessor, HttpClient? httpClient = null)
    {
        _apiKeyAccessor = apiKeyAccessor;

        _http = httpClient ?? new HttpClient
        {
            // 长文本 + 服务端边合成边发，默认 100 秒可能不够
            Timeout = TimeSpan.FromMinutes(5),
        };
    }

    public string DisplayName => "DeepSeek TTS";

    /// <summary>真实接口的身份标识，会计入缓存键。</summary>
    public string CacheIdentity => "deepseek-tts";

    /// <summary>真实调用会产生费用。</summary>
    public bool IncursCost => true;

    public async Task<byte[]> SynthesizePcmAsync(string text, string voiceId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("文本不能为空", nameof(text));

        var apiKey = _apiKeyAccessor();
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new TtsException("还没有配置 DeepSeek API Key");

        var body = JsonSerializer.Serialize(new
        {
            text,
            voice_id = voiceId,
            format = "pcm",
            filter_markdown = true,
        });

        var bodyBytes = Encoding.UTF8.GetByteCount(body);
        if (bodyBytes > MaxRequestBodyBytes)
        {
            throw new TtsException(
                $"请求体 {bodyBytes:N0} 字节，超过官方 64 KiB 上限。请分段。");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        // ResponseHeadersRead：音频是边合成边下发的，不要等整个响应体缓冲完
        using var response = await _http
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await ReadSafelyAsync(response, cancellationToken).ConfigureAwait(false);
            throw new TtsException(
                DescribeFailure(response.StatusCode, errorBody),
                (int)response.StatusCode);
        }

        // 正常响应应该是音频。如果拿回来的是 JSON，说明服务端改了协议或返回了未文档化的错误
        var mediaType = response.Content.Headers.ContentType?.MediaType;
        if (mediaType is not null && mediaType.Contains("json", StringComparison.OrdinalIgnoreCase))
        {
            var errorBody = await ReadSafelyAsync(response, cancellationToken).ConfigureAwait(false);
            throw new TtsException($"服务端返回了非音频内容（{mediaType}）：{Truncate(errorBody, 300)}");
        }

        await using var stream = await response.Content
            .ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);

        using var buffer = new MemoryStream(capacity: 256 * 1024);
        await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);

        // 官方说明：音频开始返回后再失败，响应会中途断开，必须当失败处理
        var pcm = buffer.ToArray();
        if (pcm.Length == 0)
            throw new TtsException("服务端返回了 0 字节音频（可能是响应中途断开）");

        // 偶数字节才是完整的 16 位采样帧
        if (pcm.Length % 2 != 0)
            throw new TtsException($"PCM 长度 {pcm.Length} 不是偶数字节，数据不完整");

        return pcm;
    }

    private static async Task<string> ReadSafelyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            // 错误响应体可能很大或不存在，这里只取前面一段用于诊断
            await using var stream = await response.Content
                .ReadAsStreamAsync(cancellationToken)
                .ConfigureAwait(false);

            var buffer = new byte[2048];
            var read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            return read <= 0 ? string.Empty : Encoding.UTF8.GetString(buffer, 0, read);
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    private static string DescribeFailure(HttpStatusCode status, string body)
    {
        var hint = status switch
        {
            HttpStatusCode.BadRequest =>
                "文本为空、超过限制，或未通过内容审核",
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                "API Key 无效或没有该接口的权限",
            HttpStatusCode.TooManyRequests =>
                "账号并发请求数超过上限（50），稍后重试",
            HttpStatusCode.ServiceUnavailable =>
                "服务繁忙，稍后重试",
            HttpStatusCode.GatewayTimeout =>
                "合成超时",
            _ => "请求失败",
        };

        return string.IsNullOrWhiteSpace(body)
            ? $"TTS 失败（{(int)status}）：{hint}"
            : $"TTS 失败（{(int)status}）：{hint}。服务端返回：{Truncate(body, 300)}";
    }

    private static string Truncate(string value, int max)
        => value.Length <= max ? value : value[..max] + "…";

    public void Dispose() => _http.Dispose();
}
