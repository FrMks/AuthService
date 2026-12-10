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
        // Первый запрос блокирует строку через Select ... For Update, записывает RevokedAt, созданный новый refresh и фиксирует транзакцию
        // Второй запрос ждем снятия блокировки. На ReadCommited PostgreSQL после ожидания возвращает ему обновленную версию строки
        // Второй запрос видит отзыв и возвращает 401

        // Явно выбираем Read Committed, чтобы FOR UPDATE после ожидания прочитал
        // уже зафиксированную версию строки. При Repeatable Read или Serializable
        // конкурентное изменение могло бы потребовать повторить всю транзакцию.
        var transaction = await dbContext.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        await using var transactionScope = transaction.ConfigureAwait(false);

        // FOR UPDATE удерживает блокировку строки до завершения транзакции.
        // Второй запрос с тем же токеном дождётся коммита и увидит отметку отзыва.
        List<RefreshSession> matches = await dbContext.RefreshSessions
            .FromSql($"""
                SELECT * FROM auth.refresh_sessions
                WHERE token_hash = {presentedHash}
                FOR UPDATE
                """)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        RefreshSession? current = matches.SingleOrDefault();

        // Проверяем срок после получения блокировки: токен мог истечь, пока запрос ждал.
        var now = DateTimeOffset.UtcNow;
        if (current is null || current.RevokedAt.HasValue || current.ExpiresAt <= now)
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
