using AuthService.Application.Features.Auth;
using AuthService.Contracts;
using Dapper;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Postgres.Persistence;

public sealed class AdminUserRepository(AuthDbContext dbContext) : IAdminUserRepository
{
    public async Task<IReadOnlyList<AdminUserResponse>> ListAsync(CancellationToken cancellationToken)
    {
        // Запрос начинается с auth.users. Первый LEFT JOIN связывает аккаунт с назначениями в auth.user_roles.
        // Второй LEFT JOIN связывает каждое назначение с auth.roles, чтобы получить имя роли по её ID.
        // Если назначений нет, первый LEFT JOIN оставляет строку аккаунта с NULL в полях назначения,
        // а второй сохраняет эту строку с NULL в имени роли.
        // INNER JOIN на первом шаге исключит аккаунт без назначений. INNER JOIN на втором шаге тоже
        // исключит его: созданная первым LEFT JOIN строка с NULL не найдёт совпадения в auth.roles.
        // GROUP BY собирает строки одного аккаунта в группу. array_agg собирает имена ролей этой группы
        // в массив, а ORDER BY внутри array_agg задаёт порядок имён в массиве.
        // FILTER исключает строки с NULL-именем из агрегации. Если имён не осталось, array_agg возвращает NULL.
        // COALESCE берёт первое значение, отличное от NULL: массив имён либо ARRAY[]::text[],
        // то есть пустой массив строк. Внешний ORDER BY сортирует сами аккаунты по email и ID.
        const string sql = """
            SELECT u.id, u.email,
                   COALESCE(array_agg(r.name ORDER BY r.name) FILTER (WHERE r.name IS NOT NULL), ARRAY[]::text[]) AS roles
            FROM auth.users AS u
            LEFT JOIN auth.user_roles AS ur ON ur.user_id = u.id
            LEFT JOIN auth.roles AS r ON r.id = ur.role_id
            GROUP BY u.id, u.email
            ORDER BY u.email, u.id
            """;

        // Соединением владеет AuthDbContext. Dapper читает поля строки в порядке столбцов SELECT.
        var command = new CommandDefinition(sql, cancellationToken: cancellationToken);
        var users = await dbContext.Database.GetDbConnection()
            .QueryAsync<(Guid Id, string? Email, string[] Roles)>(command)
            .ConfigureAwait(false);
        return users.Select(user => new AdminUserResponse(user.Id, user.Email, user.Roles)).ToArray();
    }
}
