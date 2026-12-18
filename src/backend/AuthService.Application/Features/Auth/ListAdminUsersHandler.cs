using AuthService.Contracts;

namespace AuthService.Application.Features.Auth;

public sealed record ListAdminUsersQuery;

public static class ListAdminUsersHandler
{
    public static Task<IReadOnlyList<AdminUserResponse>> HandleAsync(
        ListAdminUsersQuery query, IAdminUserRepository repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        // Возвращаем все аккаунты для списка в админке, включая аккаунты без роли Admin и без ролей вообще.
        return repository.ListAsync(cancellationToken);
    }
}
