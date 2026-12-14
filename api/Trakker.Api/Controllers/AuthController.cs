using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Trakker.Api.Auth;
using Trakker.Api.Contracts;
using Trakker.Api.Data;
using Trakker.Api.Domain;

namespace Trakker.Api.Controllers;

[ApiController]
[Route("api")]
public class AuthController(
    TrakkerDbContext db,
    IOAuthIdTokenValidator tokenValidator,
    IAuthService authService,
    IOptions<AuthOptions> authOptions,
    IHostEnvironment hostEnvironment) : ControllerBase
{
    [HttpPost("auth/social")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> SocialLogin(
        [FromBody] SocialLoginRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Provider) ||
            !DomainConstants.AuthProviders.Contains(request.Provider.Trim()))
        {
            return BadRequest(new { error = "Provider must be 'google' or 'apple'." });
        }

        if (string.IsNullOrWhiteSpace(request.IdToken))
        {
            return BadRequest(new { error = "idToken is required." });
        }

        try
        {
            var identity = await tokenValidator.ValidateAsync(
                request.Provider.Trim(),
                request.IdToken,
                cancellationToken);

            var response = await authService.AuthenticateExternalAsync(
                identity,
                request.DisplayName,
                cancellationToken);

            return Ok(response);
        }
        catch (SecurityTokenException ex)
        {
            return Unauthorized(new { error = "Invalid external identity token.", detail = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("auth/dev")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> DevLogin(
        [FromBody] DevLoginRequest request,
        CancellationToken cancellationToken)
    {
        if (!hostEnvironment.IsDevelopment() || !authOptions.Value.EnableDevLogin)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(request.Email))
        {
            return BadRequest(new { error = "Email is required." });
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var identity = new ValidatedExternalIdentity(
            Provider: "google",
            ProviderUserId: $"dev-{normalizedEmail}",
            Email: normalizedEmail,
            DisplayName: request.DisplayName);

        var response = await authService.AuthenticateExternalAsync(
            identity,
            request.DisplayName,
            cancellationToken);

        return Ok(response);
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserDto>> GetMe(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return NotFound();
        }

        return Ok(AuthService.ToUserDto(user));
    }

    [HttpPatch("me")]
    [Authorize]
    public async Task<ActionResult<UserDto>> UpdateMe(
        [FromBody] UpdateMeRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return NotFound();
        }

        if (request.DisplayName is not null)
        {
            var trimmed = request.DisplayName.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed.Length > 120)
            {
                return BadRequest(new { error = "displayName must be 1 to 120 characters." });
            }

            user.DisplayName = trimmed;
        }

        if (request.PreferredUnit is not null)
        {
            var unit = request.PreferredUnit.Trim().ToLowerInvariant();
            if (!DomainConstants.Units.Contains(unit))
            {
                return BadRequest(new { error = "preferredUnit must be 'lbs' or 'kg'." });
            }

            user.PreferredUnit = unit;
        }

        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        return Ok(AuthService.ToUserDto(user));
    }
}
