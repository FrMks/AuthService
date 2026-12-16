using AuthService.Application.Features.Auth;
using AuthService.Domain;
using Microsoft.AspNetCore.Identity;

namespace AuthService.Infrastructure.Postgres.Persistence;

public sealed class AccountRegistration(AuthDbContext dbContext, UserManager<Account> userManager)
    : IAccountRegistration
{
    public async Task<bool> CreateAsync(Account account, string password, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Обе операции Identity сохраняют изменения через один контекст и одну транзакцию.
        var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using var transactionScope = transaction.ConfigureAwait(false);

        // Identity сохраняет аккаунт и хеш пароля в таблице PostgreSQL auth.users.
        var created = await userManager.CreateAsync(account, password).ConfigureAwait(false);
        if (!created.Succeeded)
        {
            return false;
        }

        var assigned = await userManager.AddToRoleAsync(account, SystemRoles.User).ConfigureAwait(false);
        if (!assigned.Succeeded)
        {
            // При выходе без CommitAsync незавершённая транзакция откатит создание аккаунта.
            return false;
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }
}
