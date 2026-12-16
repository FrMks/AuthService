using AuthService.Contracts;
using AuthService.Domain;

namespace AuthService.Application.Features.Auth;

public interface IJwtTokenService
{
    IssuedJwt CreateToken(Account account, Guid sessionId, IEnumerable<string> roles);
}
