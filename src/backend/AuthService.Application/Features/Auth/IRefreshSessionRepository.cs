using AuthService.Domain;

namespace AuthService.Application.Features.Auth;

public interface IRefreshSessionRepository
{
    Task AddAsync(RefreshSession session, CancellationToken cancellationToken);
}
