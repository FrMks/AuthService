namespace AuthService.Contracts;

public sealed record IssuedJwt(string AccessToken, DateTimeOffset ExpiresAt);
