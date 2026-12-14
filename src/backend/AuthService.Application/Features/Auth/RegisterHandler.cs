using AuthService.Contracts;
using AuthService.Domain;
using Microsoft.AspNetCore.Identity;

namespace AuthService.Application.Features.Auth;

public static class RegisterHandler
{
    public static async Task<RegistrationResult> HandleAsync(
        RegisterCommand command,
        UserManager<Account> userManager,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(userManager);

        var request = command.Request;
        if (request is null ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return new RegistrationResult(null);
        }

        var account = new Account
        {
            Email = request.Email,
            UserName = request.Email,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        cancellationToken.ThrowIfCancellationRequested();
        var result = await userManager.CreateAsync(account, request.Password).ConfigureAwait(false);

        return new RegistrationResult(result.Succeeded ? account.Id : null);
    }
}
