using Microsoft.EntityFrameworkCore;
using Trakker.Api.Contracts;
using Trakker.Api.Data;
using Trakker.Api.Domain.Entities;

namespace Trakker.Api.Auth;

public interface IAuthService
{
    Task<AuthResponse> AuthenticateExternalAsync(
        ValidatedExternalIdentity externalIdentity,
        string? requestedDisplayName = null,
        CancellationToken cancellationToken = default);
}

public class AuthService(TrakkerDbContext db, IJwtTokenService jwtTokenService) : IAuthService
{
    public async Task<AuthResponse> AuthenticateExternalAsync(
        ValidatedExternalIdentity externalIdentity,
        string? requestedDisplayName = null,
        CancellationToken cancellationToken = default)
    {
        var provider = externalIdentity.Provider.Trim().ToLowerInvariant();
        var normalizedEmail = externalIdentity.Email?.Trim().ToLowerInvariant();

        var existingIdentity = await db.UserIdentities
            .Include(ui => ui.User)
            .FirstOrDefaultAsync(
                ui => ui.Provider == provider && ui.ProviderUserId == externalIdentity.ProviderUserId,
                cancellationToken);

        if (existingIdentity is not null)
        {
            var token = jwtTokenService.CreateToken(existingIdentity.User);
            return new AuthResponse(token, ToUserDto(existingIdentity.User), IsNewUser: false);
        }

        // Link to an existing user profile when the email matches across Google / Apple providers.
        User? user = null;
        if (!string.IsNullOrWhiteSpace(normalizedEmail))
        {
            user = await db.Users.FirstOrDefaultAsync(
                u => u.Email.ToLower() == normalizedEmail,
                cancellationToken);
        }

        var isNewUser = false;
        if (user is null)
        {
            if (string.IsNullOrWhiteSpace(normalizedEmail))
            {
                throw new InvalidOperationException(
                    "Email claim is required when signing in for the first time.");
            }

            var displayName = ResolveDisplayName(requestedDisplayName, externalIdentity.DisplayName, normalizedEmail);
            user = new User
            {
                Id = Guid.NewGuid(),
                Email = normalizedEmail,
                DisplayName = displayName,
                PreferredUnit = "lbs",
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            db.Users.Add(user);
            isNewUser = true;
        }

        var identity = new UserIdentity
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Provider = provider,
            ProviderUserId = externalIdentity.ProviderUserId,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.UserIdentities.Add(identity);

        await db.SaveChangesAsync(cancellationToken);

        var jwt = jwtTokenService.CreateToken(user);
        return new AuthResponse(jwt, ToUserDto(user), isNewUser);
    }

    public static UserDto ToUserDto(User user) =>
        new(user.Id, user.Email, user.DisplayName, user.PreferredUnit, user.CreatedAt);

    private static string ResolveDisplayName(string? requested, string? tokenName, string email)
    {
        var candidate = !string.IsNullOrWhiteSpace(requested)
            ? requested.Trim()
            : !string.IsNullOrWhiteSpace(tokenName)
                ? tokenName.Trim()
                : email.Split('@')[0];

        return candidate.Length > 120 ? candidate[..120] : candidate;
    }
}
