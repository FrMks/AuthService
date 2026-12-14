using AuthService.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace AuthService.Api.Auth;

public sealed class RequestUserManager(
    IUserStore<Account> store,
    IOptions<IdentityOptions> optionsAccessor,
    IPasswordHasher<Account> passwordHasher,
    IEnumerable<IUserValidator<Account>> userValidators,
    IEnumerable<IPasswordValidator<Account>> passwordValidators,
    ILookupNormalizer keyNormalizer,
    IdentityErrorDescriber errors,
    IServiceProvider services,
    ILogger<UserManager<Account>> logger,
    IHttpContextAccessor httpContextAccessor)
    : UserManager<Account>(
        store, optionsAccessor, passwordHasher, userValidators, passwordValidators,
        keyNormalizer, errors, services, logger)
{
    // Методы UserManager не принимают токен явно. Identity передаёт этот токен в хранилище.
    protected override CancellationToken CancellationToken =>
        httpContextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None;
}
