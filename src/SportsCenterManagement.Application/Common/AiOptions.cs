namespace SportsCenterManagement.Application.Common;

public static class AiOptions
{
    public const string SectionName = "Ai";

    public class GeminiOptions
    {
        public string? ApiKey { get; set; }

        /// <summary>Danh sách key để xoay vòng khi 1 key hết quota (429) / bị khoá.</summary>
        public List<string> ApiKeys { get; set; } = new();

        public string Model { get; set; } = "gemini-3.5-flash-lite";
        public bool Enabled { get; set; }

        /// <summary>Tất cả key hợp lệ (gộp ApiKey đơn + ApiKeys), đã bỏ trùng/rỗng.</summary>
        public List<string> EffectiveKeys()
        {
            var list = new List<string>();
            if (!string.IsNullOrWhiteSpace(ApiKey)) list.Add(ApiKey!.Trim());
            foreach (var k in ApiKeys)
                if (!string.IsNullOrWhiteSpace(k)) list.Add(k.Trim());
            return list.Where(k => k.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        }
    }

    public class Options
    {
        public GeminiOptions Gemini { get; set; } = new();
    }
}
