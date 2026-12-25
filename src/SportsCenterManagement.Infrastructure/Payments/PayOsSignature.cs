using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SportsCenterManagement.Infrastructure.Payments;

/// <summary>
/// Chữ ký HMAC-SHA256 (hex) của payOS, khoá = checksum key.
///   • Tạo link: "amount=..&amp;cancelUrl=..&amp;description=..&amp;orderCode=..&amp;returnUrl=.."
///   • Webhook : mọi trường của object "data", sắp xếp theo tên khoá, nối "k=v" bằng "&amp;";
///               null / "null" / "undefined" ⇒ chuỗi rỗng.
/// Xem payos.vn/docs/tich-hop-webhook/kiem-tra-du-lieu-voi-signature.
/// </summary>
public static class PayOsSignature
{
    public static string ForPaymentRequest(
        string checksumKey, long amount, string cancelUrl, string description, long orderCode, string returnUrl) =>
        Hmac(checksumKey,
            $"amount={amount}&cancelUrl={cancelUrl}&description={description}&orderCode={orderCode}&returnUrl={returnUrl}");

    public static string ForWebhookData(string checksumKey, JsonElement data) =>
        Hmac(checksumKey, WebhookDataString(data));

    public static bool VerifyWebhookData(string checksumKey, JsonElement data, string signature)
    {
        if (data.ValueKind != JsonValueKind.Object || string.IsNullOrWhiteSpace(signature)) return false;
        var dataString = WebhookDataString(data);
        var computed   = Hmac(checksumKey, dataString);
        // Log để debug — xóa sau khi xác nhận hoạt động
        Console.WriteLine($"[PayOsSignature] data_string : {dataString}");
        Console.WriteLine($"[PayOsSignature] computed_sig: {computed}");
        Console.WriteLine($"[PayOsSignature] received_sig: {signature.Trim().ToLowerInvariant()}");
        var expected = Encoding.ASCII.GetBytes(computed);
        var actual   = Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    public static string WebhookDataString(JsonElement data) =>
        string.Join('&', data.EnumerateObject()
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .Select(p => $"{p.Name}={ValueOf(p.Value)}"));

    /// <summary>Log-friendly: trả về query string đang dùng để ký (debug).</summary>
    public static string DebugWebhookDataString(JsonElement data) => WebhookDataString(data);

    private static string ValueOf(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
        JsonValueKind.String => v.GetString() is "null" or "undefined" ? string.Empty : v.GetString()!,
        JsonValueKind.True   => "true",
        JsonValueKind.False  => "false",
        _                    => v.GetRawText(),   // số: giữ nguyên dạng gốc; mảng/object: JSON
    };

    private static string Hmac(string key, string data) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(data)))
            .ToLowerInvariant();
}
