using AuthService.Contracts;

namespace AuthService.Application.Features.Auth;

public static class JwtLogoutHandler
{
    public static Task HandleAsync(
        JwtLogoutCommand command,
        IRefreshSessionRepository refreshSessionsRepository,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(refreshSessionsRepository);

        // SessionId приходит из подписанного sid. В БД это FamilyId всей цепочки,
        // по которому репозиторий отзывает refresh-записи одного входа.
        return refreshSessionsRepository.RevokeAsync(command.UserId, command.SessionId, cancellationToken);
    }
}
