using AuthService.Contracts;
using AuthService.Domain;
using Microsoft.AspNetCore.Identity;

namespace AuthService.Application.Features.Auth;

public static class RefreshHandler
{
    public static async Task<RefreshResult> HandleAsync(
        RefreshCommand command,
        // Находит refresh-сессию по хэшу, проверяет её состояние и сохраняет результат ротации.
        IRefreshSessionRepository refreshSessionsRepository,
        UserManager<Account> userManager,
        // Выпускает и подписывает новый короткоживущий access JWT после успешной ротации.
        IJwtTokenService jwtTokenService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(refreshSessionsRepository);
        ArgumentNullException.ThrowIfNull(userManager);
        ArgumentNullException.ThrowIfNull(jwtTokenService);

        var refresh = RefreshToken.Generate();

        // Ротация — одноразовая замена refresh-токена. По хэшу предъявленного токена
        // репозиторий находит и проверяет сессию, затем в одной транзакции отзывает
        // старую запись и создаёт связанную новую с тем же сроком истечения.
        // Репозиторий получает только хэши. Новый секрет остаётся в памяти до выдачи cookie.
        var rotated = await refreshSessionsRepository.RotateAsync(
            RefreshToken.Hash(command.Token),
            RefreshToken.Hash(refresh),
            cancellationToken).ConfigureAwait(false);

        if (rotated is not { } session)
            return new RefreshResult(null);

        // Заново читаем роли аккаунта после проверки refresh-сессии.
        var roles = await userManager.GetRolesAsync(session.Account).ConfigureAwait(false);

        // Новый refresh получает отдельный Id, но новый access сохраняет sid этого входа.
        var access = jwtTokenService.CreateToken(session.Account, session.FamilyId, roles);
        return new RefreshResult(new JwtSession(access, refresh, session.ExpiresAt));
    }
}
