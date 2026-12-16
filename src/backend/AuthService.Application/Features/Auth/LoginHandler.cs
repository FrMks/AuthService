using AuthService.Contracts;
using AuthService.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace AuthService.Application.Features.Auth;

public static class LoginHandler
{
    public static async Task<LoginResult> HandleAsync(
        LoginCommand command,
        UserManager<Account> userManager, // для работы с пользователями
        SignInManager<Account> signInManager, // для cookie-based аутентификации
        IJwtTokenService jwtTokenService, // для JWT-based аутентификации
        IRefreshSessionRepository refreshSessions, // для хранения refresh-токенов
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(userManager);
        ArgumentNullException.ThrowIfNull(signInManager);
        ArgumentNullException.ThrowIfNull(jwtTokenService);
        ArgumentNullException.ThrowIfNull(refreshSessions);

        var request = command.Request;
        if (request is null ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return new LoginResult(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var account = await userManager.FindByEmailAsync(request.Email).ConfigureAwait(false);
        if (account is null || !account.IsActive)
            return new LoginResult(false);

        cancellationToken.ThrowIfCancellationRequested();
        // Сохраняем политику Identity: неверные пароли учитываются для lockout.
        var signIn = await signInManager
            .CheckPasswordSignInAsync(account, request.Password, lockoutOnFailure: true)
            .ConfigureAwait(false);
        if (!signIn.Succeeded)
            return new LoginResult(false);

        cancellationToken.ThrowIfCancellationRequested();
        if (!command.UseJwt)
        {
            // IsPersistent = true означает, что cookie будет жить дольше текущей сессии браузера (т.е. после закрытия браузера).
            await signInManager.SignInAsync(account, new AuthenticationProperties { IsPersistent = true })
                .ConfigureAwait(false);
            return new LoginResult(true);
        }

        // Читаем актуальные роли после проверки пароля.
        var roles = await userManager.GetRolesAsync(account).ConfigureAwait(false);

        // Идентификатор входа записываем в JWT как sid, а в БД — как FamilyId.
        // У первой refresh-записи Id совпадает с ним. При ротации меняется только Id записи.
        var sessionId = Guid.NewGuid();
        var access = jwtTokenService.CreateToken(account, sessionId, roles);
        var refresh = RefreshToken.Generate();
        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.AddDays(7);

        await refreshSessions.AddAsync(new RefreshSession
        {
            Id = sessionId,
            FamilyId = sessionId,
            UserId = account.Id,
            TokenHash = RefreshToken.Hash(refresh),
            CreatedAt = now,
            ExpiresAt = expiresAt,
        }, cancellationToken).ConfigureAwait(false);

        return new LoginResult(true, new JwtSession(access, refresh, expiresAt));
    }
}
