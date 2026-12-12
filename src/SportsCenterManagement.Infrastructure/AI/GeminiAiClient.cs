using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.Infrastructure.AI;

/// <summary>
/// Gọi Google AI Studio (Gemini) qua REST API generateContent.
/// API key được đọc từ cấu hình runtime (<c>Ai:Gemini:ApiKey</c>) — KHÔNG hardcode trong code.
/// </summary>
public sealed class GeminiAiClient(
    HttpClient http,
    AiOptions.GeminiOptions options,
    ILogger<GeminiAiClient> logger) : IGeminiAiClient
{
    private const string BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models";

    public bool IsConfigured =>
        options.Enabled && !string.IsNullOrWhiteSpace(options.ApiKey);

    public async Task<string?> GenerateTextAsync(string prompt, CancellationToken ct = default)
    {
        if (!IsConfigured)
            return null;

        var model = string.IsNullOrWhiteSpace(options.Model) ? "gemini-3.5-flash-lite" : options.Model.Trim();
        var url = $"{BaseUrl}/{model}:generateContent?key={Uri.EscapeDataString(options.ApiKey!)}";

        var payload = new GeminiRequest
        {
            Contents =
            [
                new GeminiContent
                {
                    Parts = [new GeminiPart { Text = prompt }],
                },
            ],
            GenerationConfig = new GeminiGenerationConfig
            {
                Temperature = 0.4,
                MaxOutputTokens = 1024,
            },
        };

        // Giới hạn thời gian để không treo lâu: quá 15s thì bỏ, dùng engine luật dự phòng.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));

        try
        {
            using var res = await http.PostAsJsonAsync(url, payload, timeout.Token);
            if (!res.IsSuccessStatusCode)
            {
                var err = await res.Content.ReadAsStringAsync(ct);
                logger.LogWarning("Gemini trả về {Status}: {Body}", (int)res.StatusCode, err);
                return null;
            }

            var json = await res.Content.ReadFromJsonAsync<GeminiResponse>(timeout.Token);
            return json?.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Gọi Gemini thất bại, sẽ dùng engine luật dự phòng.");
            return null;
        }
    }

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
