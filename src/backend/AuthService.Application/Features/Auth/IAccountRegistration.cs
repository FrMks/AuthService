using AuthService.Domain;

namespace AuthService.Application.Features.Auth;

public interface IAccountRegistration
{
    // Сохраняет новый аккаунт вместе с его базовой ролью.
    Task<bool> CreateAsync(Account account, string password, CancellationToken cancellationToken);
}
