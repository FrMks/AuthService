using AuthService.Contracts;
using AuthService.Domain;
using Microsoft.AspNetCore.Identity;

namespace AuthService.Application.Features.Auth;

public static class LogoutHandler
{
    public static Task HandleAsync(
        LogoutCommand command,
        SignInManager<Account> signInManager,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(signInManager);
        // SignOutAsync не принимает токен, поэтому проверяем отмену перед удалением cookie.
        cancellationToken.ThrowIfCancellationRequested();
        return signInManager.SignOutAsync();
    }
}
