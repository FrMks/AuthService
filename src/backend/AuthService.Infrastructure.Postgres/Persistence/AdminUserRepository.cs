using AuthService.Application.Features.Auth;
using AuthService.Contracts;
using Dapper;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Postgres.Persistence;

public sealed class AdminUserRepository(AuthDbContext dbContext) : IAdminUserRepository
{
    public async Task<IReadOnlyList<AdminUserResponse>> ListAsync(CancellationToken cancellationToken)
    {
        // Пример: у anna@example.com есть роли User и Admin, а у ivan@example.com нет ролей.
        // 1. FROM auth.users AS u берёт все аккаунты, в том числе Анну и Ивана.
        // 2. LEFT JOIN auth.user_roles AS ur ищет назначения по u.id. Получаем две строки Анны
        //    с разными ur.role_id и одну строку Ивана с NULL вместо ur.role_id.
        // 3. LEFT JOIN auth.roles AS r ищет имя по ur.role_id. У Анны получаем User и Admin,
        //    а у Ивана r.name остаётся NULL. INNER JOIN на любом из этих шагов убрал бы Ивана:
        //    на первом у него нет назначения, на втором NULL не совпадает ни с одним ID роли.
        // 4. GROUP BY u.id, u.email складывает строки в две группы, по одной на аккаунт.
        // 5. SELECT u.id, u.email возвращает ID и email каждой группы. Столбец AS roles вычисляется так:
        //    FILTER исключает NULL из значений для array_agg. ORDER BY r.name внутри array_agg
        //    задаёт порядок имён в массиве: у Анны получается ["Admin", "User"], у Ивана — NULL.
        //    COALESCE берёт первое значение, отличное от NULL. У Анны остаётся массив имён,
        //    а Иван получает ARRAY[]::text[], то есть пустой массив строк [].
        // 6. Внешний ORDER BY u.email, u.id сортирует аккаунты по email, а при совпадении — по ID.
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
