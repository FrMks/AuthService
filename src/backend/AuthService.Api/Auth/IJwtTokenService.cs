using AuthService.Domain;

namespace AuthService.Api.Auth;

internal interface IJwtTokenService
{
    IssuedJwt CreateToken(Account account);
}

internal sealed record IssuedJwt(string AccessToken, DateTimeOffset ExpiresAt);
