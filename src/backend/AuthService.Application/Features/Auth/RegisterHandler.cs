using AuthService.Contracts;
using AuthService.Domain;

namespace AuthService.Application.Features.Auth;

public static class RegisterHandler
{
    public static async Task<RegistrationResult> HandleAsync(
        RegisterCommand command,
        IAccountRegistration registration,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(registration);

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
        var succeeded = await registration.CreateAsync(account, request.Password, cancellationToken)
            .ConfigureAwait(false);

        return new RegistrationResult(succeeded ? account.Id : null);
    }
}
