using AuthService.Application.Features.Auth;
using AuthService.Contracts;
using AuthService.Domain;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AuthService.Api.Auth;

internal sealed class JwtTokenService(
    string issuer,
    string audience,
    int expireMinutes,
    SymmetricSecurityKey signingKey) : IJwtTokenService
{
    // SigningCredentials используется для создания цифровой подписи JWT с использованием указанного алгоритма и ключа.
    private readonly SigningCredentials _signingCredentials =
        new(signingKey, SecurityAlgorithms.HmacSha256);

    public IssuedJwt CreateToken(Account account, Guid sessionId, IEnumerable<string> roles)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(roles);

        var email = account.Email;
        var userName = account.UserName;
        // SecurityStamp используется для проверки актуальности токена при смене пароля или других критических изменений учетной записи
        var securityStamp = account.SecurityStamp;

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(userName) ||
            string.IsNullOrWhiteSpace(securityStamp))
        {
            throw new InvalidOperationException(
                "Cannot issue a JWT because required account data is missing.");
        }

        // JWT хранит время с точностью до секунды.
        var issuedAt = DateTimeOffset.FromUnixTimeSeconds(
            DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var expiresAt = issuedAt.AddMinutes(expireMinutes);

        // SecurityTokenDescriptor используется для создания токена с заданными параметрами, включая издателя, аудиторию, время жизни и подпись.
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = issuedAt.UtcDateTime,
            NotBefore = issuedAt.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = _signingCredentials,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = account.Id.ToString(),
                // sid связывает JWT с цепочкой одного входа и сохраняется при ротации.
                ["sid"] = sessionId.ToString(),
                // Два JWT, выданные в одну секунду, получают разные идентификаторы.
                ["jti"] = Guid.NewGuid().ToString(),
                ["email"] = email,
                ["name"] = userName,
                ["security_stamp"] = securityStamp,
                // JWT хранит снимок ролей. Права определяет сервер по матрице RolePermissions.
                ["role"] = roles.ToArray(),
            },
        };

        var accessToken = new JsonWebTokenHandler().CreateToken(descriptor);

        return new IssuedJwt(accessToken, expiresAt);
    }
}
