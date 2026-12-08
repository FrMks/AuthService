namespace AuthService.Contracts;

public sealed record JwtLoginResponse(
    string AccesToken,
    DateTimeOffset ExpiresAt);
