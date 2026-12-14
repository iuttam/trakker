namespace Trakker.Api.Auth;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = "trakker-api";
    public string Audience { get; set; } = "trakker-ui";
    public string SigningKey { get; set; } = string.Empty;
    public int ExpirationMinutes { get; set; } = 10080;
}

public class AuthOptions
{
    public const string SectionName = "Auth";
    public string GoogleClientId { get; set; } = string.Empty;
    public string AppleClientId { get; set; } = string.Empty;
    public bool EnableDevLogin { get; set; }
}
