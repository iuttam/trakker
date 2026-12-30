namespace Trakker.Api.Coach;

public class GeminiOptions
{
    public const string SectionName = "Gemini";

    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gemini-3.5-flash-lite";
    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1beta";
    public int MaxToolIterations { get; set; } = 5;
    public int TimeoutSeconds { get; set; } = 20;
}
