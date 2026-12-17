using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.Infrastructure.AI;

/// <summary>
/// Gọi Google AI Studio (Gemini) qua REST API generateContent.
/// API key được đọc từ cấu hình runtime (<c>Ai:Gemini:ApiKey</c>) — KHÔNG hardcode trong code.
/// Key được gửi qua header <c>x-goog-api-key</c> (không truyền trên URL).
/// </summary>
public sealed class GeminiAiClient(
    HttpClient http,
    AiOptions.GeminiOptions options,
    ILogger<GeminiAiClient> logger) : IGeminiAiClient
{
    private const string BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models";

    // Con trỏ xoay vòng dùng chung cho mọi instance (client có thể scoped/transient).
    private static int _rotation;

    public bool IsConfigured =>
        options.Enabled && options.EffectiveKeys().Count > 0;

    public async Task<string?> GenerateTextAsync(string prompt, CancellationToken ct = default, bool jsonOutput = false)
    {
        var keys = options.EffectiveKeys();
        if (!options.Enabled || keys.Count == 0)
        {
            logger.LogWarning("Gemini chưa cấu hình (không có key hoặc Enabled=false), dùng engine luật dự phòng.");
            return null;
        }

        var model = string.IsNullOrWhiteSpace(options.Model) ? "gemini-3.5-flash-lite" : options.Model.Trim();
        var url = $"{BaseUrl}/{model}:generateContent";

        var payload = new GeminiRequest
        {
            Contents = [new GeminiContent { Parts = [new GeminiPart { Text = prompt }] }],
            GenerationConfig = new GeminiGenerationConfig
            {
                Temperature = 0.4,
                MaxOutputTokens = 8192,
                ResponseMimeType = jsonOutput ? "application/json" : null,
            },
        };
        var body = JsonSerializer.Serialize(payload);

        // Xoay vòng: bắt đầu từ key kế tiếp, gặp key hết quota/khoá thì nhảy sang key khác.
        var start = (int)((uint)Interlocked.Increment(ref _rotation) % (uint)keys.Count);
        for (var k = 0; k < keys.Count; k++)
        {
            var key = keys[(start + k) % keys.Count];
            var text = await TryWithKeyAsync(key, url, body, ct);
            if (!string.IsNullOrWhiteSpace(text))
            {
                logger.LogInformation("Gemini trả lời ({Len} ký tự) bằng key …{Mask}.", text!.Length, Mask(key));
                return text;
            }
            // Key này thất bại (hết quota/khoá/lỗi) → thử key kế tiếp.
            logger.LogWarning("Key …{Mask} thất bại, chuyển key khác ({K}/{Total}).", Mask(key), k + 1, keys.Count);
        }

        logger.LogWarning("Tất cả {Total} key Gemini đều thất bại, dùng engine luật dự phòng.", keys.Count);
        return null;
    }

    /// <summary>Gọi Gemini bằng 1 key; trả text hoặc null. Chỉ retry lỗi tạm thời (5xx/mạng), KHÔNG retry 429/4xx.</summary>
    private async Task<string?> TryWithKeyAsync(string key, string url, string body, CancellationToken ct)
    {
        const int maxAttempts = 2;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, url);
            req.Headers.TryAddWithoutValidation("x-goog-api-key", key);
            req.Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));

            try
            {
                using var res = await http.SendAsync(req, timeout.Token);

                if (res.IsSuccessStatusCode)
                {
                    var json = await res.Content.ReadFromJsonAsync<GeminiResponse>(timeout.Token);
                    var text = json?.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text;
                    if (!string.IsNullOrWhiteSpace(text)) return text;
                }

                var status = (int)res.StatusCode;
                var err = await res.Content.ReadAsStringAsync(ct);
                logger.LogWarning("Gemini trả về {Status} (key …{Mask}, lần {Attempt}/{Max}): {Body}",
                    status, Mask(key), attempt, maxAttempts, err);

                // 429/4xx: key này hỏng/hết quota → bỏ ngay (không retry, không đốt quota).
                if (status is 400 or 401 or 403 or 404 or 429) return null;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Gọi Gemini quá thời gian (key …{Mask}, lần {Attempt}/{Max}).", Mask(key), attempt, maxAttempts);
            }
            catch (HttpRequestException ex)
            {
                logger.LogWarning(ex, "Lỗi mạng gọi Gemini (key …{Mask}, lần {Attempt}/{Max}).", Mask(key), attempt, maxAttempts);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Gọi Gemini thất bại (key …{Mask}, lần {Attempt}/{Max}).", Mask(key), attempt, maxAttempts);
            }

            if (attempt < maxAttempts) await Task.Delay(TimeSpan.FromMilliseconds(400 * attempt), ct);
        }
        return null;
    }

    private static string Mask(string key) => key.Length <= 4 ? "****" : key[^4..];

    // ── Kiểu request/response của Gemini generateContent ─────────────────
    private sealed class GeminiRequest
    {
        [JsonPropertyName("contents")] public GeminiContent[] Contents { get; init; } = [];
        [JsonPropertyName("generationConfig")] public GeminiGenerationConfig GenerationConfig { get; init; } = new();
    }

    private sealed class GeminiContent
    {
        [JsonPropertyName("parts")] public GeminiPart[] Parts { get; init; } = [];
    }

    private sealed class GeminiPart
    {
        [JsonPropertyName("text")] public string Text { get; init; } = string.Empty;
    }

    private sealed class GeminiGenerationConfig
    {
        [JsonPropertyName("temperature")] public double Temperature { get; init; }
        [JsonPropertyName("maxOutputTokens")] public int MaxOutputTokens { get; init; }
        [JsonPropertyName("responseMimeType")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ResponseMimeType { get; init; }
    }

    private sealed class GeminiResponse
    {
        [JsonPropertyName("candidates")] public GeminiCandidate[]? Candidates { get; init; }
    }

    private sealed class GeminiCandidate
    {
        [JsonPropertyName("content")] public GeminiContent? Content { get; init; }
    }
}
