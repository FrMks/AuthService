using AuthService.Domain;

namespace AuthService.Application.Features.Auth;

public interface IRefreshSessionRepository
{
    Task AddAsync(RefreshSession session, CancellationToken cancellationToken);

    Task<(Account Account, Guid FamilyId, DateTimeOffset ExpiresAt)?> RotateAsync(
        string presentedHash,
        string replacementHash,
        CancellationToken cancellationToken);

    Task RevokeAsync(Guid userId, Guid familyId, CancellationToken cancellationToken);
}
