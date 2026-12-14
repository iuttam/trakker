using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Trakker.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (!Guid.TryParse(raw, out var userId))
        {
            throw new UnauthorizedAccessException("Missing or invalid user identifier claim.");
        }

        return userId;
    }
}
