using System.Data;
using AuthService.Application.Features.Auth;
using AuthService.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AuthService.Infrastructure.Postgres.Persistence;

public sealed class AccountRoleRepository(
    AuthDbContext dbContext,
    UserManager<Account> userManager,
    RoleManager<Role> roleManager)
    : IAccountRoleRepository
{
    public async Task<RoleChangeResult> AssignAsync(Guid accountId, string roleName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var account = await userManager.FindByIdAsync(accountId.ToString()).ConfigureAwait(false);
        if (account is null)
        {
            return RoleChangeResult.AccountNotFound;
        }

        if (!await roleManager.RoleExistsAsync(roleName).ConfigureAwait(false))
        {
            return RoleChangeResult.SystemRoleMissing;
        }

        IdentityResult result;
        try
        {
            result = await userManager.AddToRoleAsync(account, roleName).ConfigureAwait(false);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_user_roles" })
        {
            // Параллельный запрос уже сохранил ту же пару аккаунт–роль.
            return RoleChangeResult.Succeeded;
        }

        if (result.Succeeded || result.Errors.All(error => error.Code == nameof(IdentityErrorDescriber.UserAlreadyInRole)))
        {
            return RoleChangeResult.Succeeded;
        }

        if (result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure)))
        {
            // При конфликте проверяем, успел ли другой запрос назначить именно эту роль.
            return await userManager.IsInRoleAsync(account, roleName).ConfigureAwait(false)
                ? RoleChangeResult.Succeeded
                : RoleChangeResult.Conflict;
        }

        return RoleChangeResult.Failed;
    }

    public async Task<RoleChangeResult> RemoveAsync(Guid accountId, string roleName, CancellationToken cancellationToken)
    {
        // Проверка числа администраторов и снятие роли входят в одну сериализуемую транзакцию.
        // PostgreSQL прервёт одну из двух конкурентных транзакций, если обе снимут последних администраторов.
        var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            .ConfigureAwait(false);
        await using var transactionScope = transaction.ConfigureAwait(false);

        try
        {
            var account = await userManager.FindByIdAsync(accountId.ToString()).ConfigureAwait(false);
            if (account is null)
            {
                return RoleChangeResult.AccountNotFound;
            }

            if (!await roleManager.RoleExistsAsync(roleName).ConfigureAwait(false))
            {
                return RoleChangeResult.SystemRoleMissing;
            }

            // Повторное снятие роли с существующего аккаунта считается успешным.
            if (!await userManager.IsInRoleAsync(account, roleName).ConfigureAwait(false))
            {
                return RoleChangeResult.Succeeded;
            }

            // При снятии Admin считаем, сколько аккаунтов сейчас имеют эту роль.
            // Если таких аккаунтов не больше одного, отклоняем запрос, чтобы сохранить последнего администратора.
            if (roleName == SystemRoles.Admin &&
                (await userManager.GetUsersInRoleAsync(SystemRoles.Admin).ConfigureAwait(false)).Count <= 1)
            {
                return RoleChangeResult.LastAdministrator;
            }

            var result = await userManager.RemoveFromRoleAsync(account, roleName).ConfigureAwait(false);
            if (!result.Succeeded)
            {
                return result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure))
                    ? RoleChangeResult.Conflict
                    : RoleChangeResult.Failed;
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return RoleChangeResult.Succeeded;
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.SerializationFailure)
        {
            return RoleChangeResult.Conflict;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.SerializationFailure })
        {
            return RoleChangeResult.Conflict;
        }
    }
}
