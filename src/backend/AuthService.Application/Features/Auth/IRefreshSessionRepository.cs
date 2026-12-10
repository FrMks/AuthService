using AuthService.Domain;

namespace AuthService.Application.Features.Auth;

public interface IRefreshSessionRepository
{
    Task AddAsync(RefreshSession session, CancellationToken cancellationToken);

    Task<(Account Account, DateTimeOffset ExpiresAt)?> RotateAsync(
        string presentedHash,
        string replacementHash,
        CancellationToken cancellationToken);
}
