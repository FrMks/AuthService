namespace AuthService.Contracts;

public sealed class JwtSession(IssuedJwt access, string refresh, DateTimeOffset refreshExpiresAt)
{
    public IssuedJwt Access { get; } = access;
    public string Refresh { get; } = refresh;
    public DateTimeOffset RefreshExpiresAt { get; } = refreshExpiresAt;
}
