using AuthService.Application.Features.Auth;
using AuthService.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AuthService.Infrastructure.Postgres.Persistence;

public sealed class AccountRoleAssignment(UserManager<Account> userManager, RoleManager<Role> roleManager)
    : IAccountRoleAssignment
{
    public async Task<AssignRoleResult> AssignAsync(Guid accountId, string roleName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var account = await userManager.FindByIdAsync(accountId.ToString()).ConfigureAwait(false);
        if (account is null)
        {
            return AssignRoleResult.AccountNotFound;
        }

        if (!await roleManager.RoleExistsAsync(roleName).ConfigureAwait(false))
        {
            return AssignRoleResult.SystemRoleMissing;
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
            return AssignRoleResult.Succeeded;
        }

        if (result.Succeeded || result.Errors.All(error => error.Code == nameof(IdentityErrorDescriber.UserAlreadyInRole)))
        {
            return AssignRoleResult.Succeeded;
        }

        if (result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure)))
        {
            // При конфликте проверяем, успел ли другой запрос назначить именно эту роль.
            return await userManager.IsInRoleAsync(account, roleName).ConfigureAwait(false)
                ? AssignRoleResult.Succeeded
                : AssignRoleResult.Conflict;
        }

        return AssignRoleResult.Failed;
    }
}
