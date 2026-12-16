using AuthService.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AuthService.Api;

internal static class SystemRoleSeeder
{
    // IServiceProvider — контейнер DI приложения, через который создаём область и получаем сервисы.
    public static async Task SeedAsync(IServiceProvider services)
    {
        string[] roleNames = [SystemRoles.User, SystemRoles.Employee, SystemRoles.Moderator, SystemRoles.Admin];

        foreach (var roleName in roleNames)
        {
            // Область DI выдаёт свой RoleManager и AuthDbContext и освобождает их после обработки роли.
            // Отдельный контекст для каждой роли не переносит неудачную вставку на следующую роль.
            using var scope = services.CreateScope();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<Role>>();

            // RoleExistsAsync нормализует имя и через хранилище Identity ищет его в auth.roles.normalized_name.
            if (await roleManager.RoleExistsAsync(roleName).ConfigureAwait(false))
            {
                continue;
            }

            // IdentityResult сообщает об успехе операции или содержит коды и описания ошибок Identity.
            IdentityResult result;
            try
            {
                result = await roleManager.CreateAsync(new Role { Name = roleName }).ConfigureAwait(false);
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "RoleNameIndex" })
            {
                // Другой экземпляр приложения успел создать роль после нашей проверки.
                continue;
            }

            if (result.Succeeded ||
                (result.Errors.All(error => error.Code == nameof(IdentityErrorDescriber.DuplicateRoleName)) &&
                 await roleManager.RoleExistsAsync(roleName).ConfigureAwait(false)))
            {
                continue;
            }

            // Без системных ролей приложение не должно начинать обслуживать запросы.
            var errors = string.Join(", ", result.Errors.Select(error => $"{error.Code}: {error.Description}"));
            throw new InvalidOperationException($"Failed to create system role '{roleName}': {errors}");
        }
    }
}
