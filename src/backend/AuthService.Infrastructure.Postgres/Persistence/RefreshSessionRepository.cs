using System.Data;
using AuthService.Application.Features.Auth;
using AuthService.Domain;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Postgres.Persistence;

public sealed class RefreshSessionRepository(AuthDbContext dbContext) : IRefreshSessionRepository
{
    public async Task AddAsync(RefreshSession session, CancellationToken cancellationToken)
    {
        dbContext.RefreshSessions.Add(session);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<(Account Account, DateTimeOffset ExpiresAt)?> RotateAsync(
        string presentedHash,
        string replacementHash,
        CancellationToken cancellationToken)
    {
        // При Read Committed запрос после получения блокировки видит изменения,
        // которые предыдущая транзакция успела зафиксировать.
        var transaction = await dbContext.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        await using var transactionScope = transaction.ConfigureAwait(false);

        // 1. Пришёл действующий B из цепочки A → B. По хэшу находим B и его
        // FamilyId = A. Блокируем первую запись A, затем заменяем B на C.
        //
        // 2. Повторно пришёл уже отозванный A. По хэшу находим A с тем же
        // FamilyId = A и блокируем ту же строку. Если B успел обновиться до C,
        // отзыв дождётся завершения ротации и погасит C вместе со всей цепочкой.
        var roots = await dbContext.RefreshSessions
            .FromSql($"""
                SELECT root.* FROM auth.refresh_sessions AS root
                WHERE root.id = (
                    SELECT session.family_id FROM auth.refresh_sessions AS session
                    WHERE session.token_hash = {presentedHash}
                )
                FOR UPDATE OF root
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        // Если хэш известен, roots содержит первую запись цепочки даже для
        // отозванного или истёкшего токена. Если хэш неизвестен, список пуст.
        // Состояние предъявленного токена проверяем отдельным запросом ниже.
        if (roots.Count == 0)
            return null;

        // Читаем предъявленный токен отдельным запросом после ожидания блокировки.
        var current = await dbContext.RefreshSessions.SingleOrDefaultAsync(
            session => session.TokenHash == presentedHash,
            cancellationToken).ConfigureAwait(false);
        if (current is null)
            return null;

        var now = DateTimeOffset.UtcNow;
        if (current.RevokedAt.HasValue) // Секрет снова пришел после того, как сервер пометил его отозванным
        {
            // Повторное предъявление означает возможную компрометацию. Отзываем
            // оставшиеся токены этого входа и сохраняем прежние отметки отзыва.
            await dbContext.RefreshSessions
                .Where(session => session.FamilyId == current.FamilyId && session.RevokedAt == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedAt, now),
                    cancellationToken).ConfigureAwait(false);

            // Фиксируем отзыв до возврата результата, который контроллер преобразует в 401.
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        if (current.ExpiresAt <= now)
            return null;

        var account = await dbContext.Accounts.SingleOrDefaultAsync(
            account => account.Id == current.UserId && account.IsActive,
            cancellationToken).ConfigureAwait(false);
        if (account is null)
            return null;

        var replacement = new RefreshSession
        {
            Id = Guid.NewGuid(),
            FamilyId = current.FamilyId,
            UserId = current.UserId,
            TokenHash = replacementHash,
            CreatedAt = now,
            // Ротация сохраняет срок исходного входа. У всей цепочки одна дата истечения.
            ExpiresAt = current.ExpiresAt,
        };
        dbContext.RefreshSessions.Add(replacement);
        current.RevokedAt = now;
        // Сохраняем ссылку на токен, выданный взамен. Старая запись с хэшем
        // позволяет распознать повторное предъявление и найти цепочку по FamilyId.
        current.ReplacedById = replacement.Id;

        // Вставка новой строки и отзыв старой фиксируются вместе.
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return (account, replacement.ExpiresAt);
    }
}
