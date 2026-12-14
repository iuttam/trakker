using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Trakker.Api.Auth;

public record ValidatedExternalIdentity(
    string Provider,
    string ProviderUserId,
    string? Email,
    string? DisplayName
);

public interface IOAuthIdTokenValidator
{
    Task<ValidatedExternalIdentity> ValidateAsync(string provider, string idToken, CancellationToken cancellationToken = default);
}

public class OidcIdTokenValidator(IOptions<AuthOptions> authOptions) : IOAuthIdTokenValidator
{
    private sealed record ProviderConfig(string MetadataAddress, string[] ValidIssuers, Func<AuthOptions, string> GetAudience);

    private static readonly Dictionary<string, ProviderConfig> Providers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["google"] = new ProviderConfig(
            "https://accounts.google.com/.well-known/openid-configuration",
            ["https://accounts.google.com", "accounts.google.com"],
            o => o.GoogleClientId),
        ["apple"] = new ProviderConfig(
            "https://appleid.apple.com/.well-known/openid-configuration",
            ["https://appleid.apple.com"],
            o => o.AppleClientId)
    };

    private readonly ConcurrentDictionary<string, ConfigurationManager<OpenIdConnectConfiguration>> _configManagers = new(StringComparer.OrdinalIgnoreCase);
    private readonly AuthOptions _authOptions = authOptions.Value;

    public async Task<ValidatedExternalIdentity> ValidateAsync(
        string provider,
        string idToken,
        CancellationToken cancellationToken = default)
    {
        if (!Providers.TryGetValue(provider, out var config))
        {
            throw new ArgumentException($"Unsupported authentication provider '{provider}'.", nameof(provider));
        }

        var audience = config.GetAudience(_authOptions);
        if (string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException($"OAuth client ID is not configured for provider '{provider}'.");
        }

        var configManager = _configManagers.GetOrAdd(
            provider,
            _ => new ConfigurationManager<OpenIdConnectConfiguration>(
                config.MetadataAddress,
                new OpenIdConnectConfigurationRetriever()));

        var oidcConfig = await configManager.GetConfigurationAsync(cancellationToken);

        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuers = config.ValidIssuers,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = oidcConfig.SigningKeys
        };

        var handler = new JwtSecurityTokenHandler();
        var principal = handler.ValidateToken(idToken, validationParameters, out _);

        var subject = principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new SecurityTokenException("Token is missing subject claim.");

        var email = principal.FindFirstValue(JwtRegisteredClaimNames.Email)
            ?? principal.FindFirstValue(ClaimTypes.Email);

        var name = principal.FindFirstValue(JwtRegisteredClaimNames.Name)
            ?? principal.FindFirstValue(ClaimTypes.Name);

        return new ValidatedExternalIdentity(provider.ToLowerInvariant(), subject, email, name);
    }
}
