using AuthService.Contracts;
using AuthService.Domain;
using Microsoft.AspNetCore.Identity;

namespace AuthService.Application.Features.Auth;

public static class LogoutHandler
{
    public static Task HandleAsync(LogoutCommand command, SignInManager<Account> signInManager)
    {
        ArgumentNullException.ThrowIfNull(signInManager);
        return signInManager.SignOutAsync();
    }
}
