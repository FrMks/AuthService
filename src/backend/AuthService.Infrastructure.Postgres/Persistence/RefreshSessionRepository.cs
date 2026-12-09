using AuthService.Application.Features.Auth;
using AuthService.Domain;

namespace AuthService.Infrastructure.Postgres.Persistence;

public sealed class RefreshSessionRepository(AuthDbContext dbContext) : IRefreshSessionRepository
{
    public async Task AddAsync(RefreshSession session, CancellationToken cancellationToken)
    {
        dbContext.RefreshSessions.Add(session);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
