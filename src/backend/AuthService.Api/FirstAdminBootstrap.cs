using System.Data;
using AuthService.Domain;
using AuthService.Infrastructure.Postgres.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AuthService.Api;

internal static class FirstAdminBootstrap
{
    public static async Task RunAsync(WebApplication app)
    {
        var email = app.Configuration["BootstrapAdmin:Email"]?.Trim();
        if (string.IsNullOrEmpty(email))
        {
            return;
        }

        using var scope = app.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();

        // Сериализуем проверку и назначение, чтобы параллельные запуски не создали двух первых администраторов.
        var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            .ConfigureAwait(false);
        await using var transactionScope = transaction.ConfigureAwait(false);

        var administrators = await userManager.GetUsersInRoleAsync(SystemRoles.Admin).ConfigureAwait(false);
        if (administrators.Count > 0)
        {
            return;
        }

        // Самостоятельная регистрация не подтверждает, что аккаунт принадлежит владельцу email.
        var account = await userManager.FindByEmailAsync(email).ConfigureAwait(false);
        if (account is not { IsActive: true, EmailConfirmed: true })
        {
            Log.Warning("First administrator bootstrap is waiting for an active account with a confirmed email.");
            return;
        }

        var result = await userManager.AddToRoleAsync(account, SystemRoles.Admin).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            var codes = string.Join(", ", result.Errors.Select(error => error.Code));
            throw new InvalidOperationException($"Failed to assign the initial Admin role: {codes}");
        }

        await transaction.CommitAsync().ConfigureAwait(false);
    }
}
