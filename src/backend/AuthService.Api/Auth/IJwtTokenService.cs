using AuthService.Domain;

namespace AuthService.Api.Auth;

public interface IJwtTokenService
{
    IssuedJwt CreateToken(Account account);
}

public sealed record IssuedJwt(string AccessToken, DateTimeOffset ExpiresAt);
