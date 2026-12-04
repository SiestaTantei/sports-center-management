using System.Globalization;
using System.Text;

namespace SportsCenterManagement.Infrastructure.Payments;

/// <summary>
/// Sinh chuỗi VietQR theo chuẩn EMVCo Merchant-Presented QR + quy định NAPAS (chuyển nhanh 24/7 tới tài khoản).
/// Mọi app ngân hàng Việt Nam quét được, tự điền: ngân hàng, số tài khoản, số tiền, nội dung.
///
/// Cấu trúc mỗi trường: ID (2 số) + độ dài (2 số) + giá trị.
/// </summary>
public static class VietQrPayload
{
    private const string NapasGuid          = "A000000727";
    private const string ServiceToAccount   = "QRIBFTTA";   // chuyển tới số tài khoản
    private const string CurrencyVnd        = "704";
    private const string CountryVn          = "VN";

    public static string Build(string bankBin, string accountNo, decimal amount, string transferContent)
    {
        var beneficiary = Field("00", bankBin) + Field("01", accountNo);
        var merchantAccount =
            Field("00", NapasGuid) +
            Field("01", beneficiary) +
            Field("02", ServiceToAccount);

        var sb = new StringBuilder()
            .Append(Field("00", "01"))                    // Payload format indicator
            .Append(Field("01", "12"))                    // 12 = QR động (có số tiền, dùng 1 lần)
            .Append(Field("38", merchantAccount))         // Thông tin tài khoản nhận (NAPAS)
            .Append(Field("53", CurrencyVnd))
            .Append(Field("54", decimal.Truncate(amount).ToString(CultureInfo.InvariantCulture)))
            .Append(Field("58", CountryVn))
            .Append(Field("62", Field("08", transferContent)))   // 62.08 = nội dung chuyển khoản
            .Append("6304");                              // CRC: ID 63, dài 4 — giá trị tính trên toàn chuỗi phía trước

        var payload = sb.ToString();
        return payload + Crc16Ccitt(payload);
    }

    private static string Field(string id, string value)
    {
        if (value.Length is 0 or > 99)
            throw new ArgumentException($"Trường VietQR {id} phải dài 1–99 ký tự.", nameof(value));
        return id + value.Length.ToString("D2") + value;
    }

    /// <summary>CRC-16/CCITT-FALSE (poly 0x1021, init 0xFFFF) — chuẩn EMVCo yêu cầu.</summary>
    internal static string Crc16Ccitt(string data)
    {
        ushort crc = 0xFFFF;
        foreach (var b in Encoding.ASCII.GetBytes(data))
        {
            crc ^= (ushort)(b << 8);
            for (var i = 0; i < 8; i++)
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
        }
        return crc.ToString("X4");
    }
}
