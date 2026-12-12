namespace SportsCenterManagement.Application.Common;

public static class AiOptions
{
    public const string SectionName = "Ai";

    public class GeminiOptions
    {
        public string? ApiKey { get; set; }
        public string Model { get; set; } = "gemini-3.5-flash-lite";
        public bool Enabled { get; set; }
    }

    public class Options
    {
        public GeminiOptions Gemini { get; set; } = new();
    }
}
