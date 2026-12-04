using QRCoder;

namespace SportsCenterManagement.Infrastructure.Payments;

/// <summary>Vẽ QR thành PNG data URL — sinh ngay trên server, không gọi dịch vụ ngoài.</summary>
internal static class QrImage
{
    public static string ToPngDataUrl(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data      = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(pixelsPerModule: 8);
        return $"data:image/png;base64,{Convert.ToBase64String(png)}";
    }
}
