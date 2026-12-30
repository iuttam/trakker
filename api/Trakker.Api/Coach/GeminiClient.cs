using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Trakker.Api.Coach;

public class GeminiRateLimitException(string message) : Exception(message);

public class GeminiConfigurationException(string message) : Exception(message);

public record GeminiFunctionCall(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("args")] JsonElement? Args
);

public record GeminiFunctionResponse(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("response")] object Response
);

public record GeminiPart
{
    [JsonPropertyName("text")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Text { get; init; }

    [JsonPropertyName("functionCall")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GeminiFunctionCall? FunctionCall { get; init; }

    [JsonPropertyName("functionResponse")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GeminiFunctionResponse? FunctionResponse { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; init; }
}

public record GeminiContent(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("parts")] IReadOnlyList<GeminiPart> Parts
)
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; init; }
}

public record GeminiToolDeclaration(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("parameters")] object Parameters
);

public record GeminiGenerateRequest
{
    [JsonPropertyName("systemInstruction")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GeminiContent? SystemInstruction { get; init; }

    [JsonPropertyName("contents")]
    public required IReadOnlyList<GeminiContent> Contents { get; init; }

    [JsonPropertyName("tools")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<object>? Tools { get; init; }
}

public record GeminiCandidate(
    [property: JsonPropertyName("content")] GeminiContent? Content
);

public record GeminiGenerateResponse(
    [property: JsonPropertyName("candidates")] IReadOnlyList<GeminiCandidate>? Candidates
);

public interface IGeminiClient
{
    Task<GeminiContent> GenerateContentAsync(
        string systemInstruction,
        IReadOnlyList<GeminiContent> contents,
        IReadOnlyList<GeminiToolDeclaration> tools,
        CancellationToken cancellationToken = default);
}

public class GeminiClient(
    HttpClient httpClient,
    IOptions<GeminiOptions> options,
    ILogger<GeminiClient> logger) : IGeminiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<GeminiContent> GenerateContentAsync(
        string systemInstruction,
        IReadOnlyList<GeminiContent> contents,
        IReadOnlyList<GeminiToolDeclaration> tools,
        CancellationToken cancellationToken = default)
    {
        var cfg = options.Value;
        if (string.IsNullOrWhiteSpace(cfg.ApiKey))
        {
            throw new GeminiConfigurationException("Gemini API key is not configured.");
        }

        var url = $"{cfg.BaseUrl.TrimEnd('/')}/models/{cfg.Model}:generateContent?key={Uri.EscapeDataString(cfg.ApiKey)}";

        var payload = new GeminiGenerateRequest
        {
            SystemInstruction = new GeminiContent("user", [new GeminiPart { Text = systemInstruction }]),
            Contents = contents,
            Tools = tools.Count > 0
                ? [new { functionDeclarations = tools }]
                : null
        };

        using var response = await httpClient.PostAsJsonAsync(url, payload, JsonOptions, cancellationToken);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            throw new GeminiRateLimitException("Gemini API rate limit reached.");
        }

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            logger.LogWarning("Gemini API returned {StatusCode}: {Body}", (int)response.StatusCode, body);
            throw new HttpRequestException($"Gemini API request failed with status {(int)response.StatusCode}.");
        }

        var parsed = await response.Content.ReadFromJsonAsync<GeminiGenerateResponse>(JsonOptions, cancellationToken);
        var content = parsed?.Candidates?.FirstOrDefault()?.Content;
        if (content is null || content.Parts.Count == 0)
        {
            throw new InvalidOperationException("Gemini API returned an empty response.");
        }

        return content;
    }
}
