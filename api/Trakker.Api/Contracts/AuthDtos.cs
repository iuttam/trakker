namespace Trakker.Api.Contracts;

public record UserDto(
    Guid Id,
    string Email,
    string DisplayName,
    string PreferredUnit,
    DateTimeOffset CreatedAt
);

public record UpdateMeRequest(
    string? DisplayName,
    string? PreferredUnit
);

public record SocialLoginRequest(
    string Provider,
    string IdToken,
    string? DisplayName
);

public record DevLoginRequest(
    string Email,
    string? DisplayName
);

public record AuthResponse(
    string Token,
    UserDto User,
    bool IsNewUser
);
