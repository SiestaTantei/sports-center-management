namespace SportsCenterManagement.Application.Services.Interfaces;

/// <summary>
/// Cổng gọi dịch vụ AI sinh văn bản (Google AI Studio / Gemini).
/// Trả <c>null</c> khi chưa cấu hình hoặc gọi thất bại để nơi dùng tự fallback về engine luật.
/// </summary>
public interface IGeminiAiClient
{
    /// <summary>Đã cấu hình API key hợp lệ &amp; bật tính năng chưa.</summary>
    bool IsConfigured { get; }

    /// <summary>Gửi prompt, trả về nội dung text do model sinh ra (hoặc null nếu lỗi/không cấu hình).</summary>
    /// <param name="jsonOutput">true: ép model trả JSON (dùng khi cần parse); false: văn bản thường cho chat.</param>
    Task<string?> GenerateTextAsync(string prompt, CancellationToken ct = default, bool jsonOutput = false);
}
