namespace AuthService.Contracts;

public sealed record JwtLoginResponse(
    string AccessToken,
    DateTimeOffset ExpiresAt);
