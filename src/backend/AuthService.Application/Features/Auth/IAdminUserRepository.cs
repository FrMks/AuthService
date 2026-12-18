using AuthService.Contracts;

namespace AuthService.Application.Features.Auth;

public interface IAdminUserRepository
{
    // Возвращает список аккаунтов с назначенными ролями для админки.
    Task<IReadOnlyList<AdminUserResponse>> ListAsync(CancellationToken cancellationToken);
}
