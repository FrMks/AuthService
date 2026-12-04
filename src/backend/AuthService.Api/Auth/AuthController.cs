using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using AuthService.Contracts;
using AuthService.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace AuthService.Api.Auth;

[ApiController]
[Route("auth")]
[SuppressMessage(
    "Design",
    "CA1515",
    Justification = "ASP.NET Core MVC requires public controllers for discovery.")]
public sealed class AuthController : ControllerBase
{
    private readonly UserManager<Account> _userManager;
    private readonly IOptions<IdentityOptions> _identityOptions;

    public AuthController(
        UserManager<Account> userManager,
        IOptions<IdentityOptions> identityOptions)
    {
        _userManager = userManager;
        _identityOptions = identityOptions;
    }

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        if (request is null ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new { message = "Registration failed." });
        }

        var account = new Account
        {
            Email = request.Email,
            UserName = request.Email,
            CreatedAt = DateTimeOffset.UtcNow
        };

        var result = await _userManager
            .CreateAsync(account, request.Password)
            .ConfigureAwait(false);

        if (!result.Succeeded)
        {
            // Возвращаем общий ответ, чтобы не раскрывать детали проверки учетной записи
            return BadRequest( new { message = "Registration failed."});
        }

        // Регистрация только создает пользователя.
        // Cookie будет выдана отдельно после успешного login через SignInManager.
        return Ok(new
        {
            userId = account.Id,
        });
    }

    [Authorize]
    [HttpGet("me")]
    public IActionResult GetCurrentUser()
    {
        // Настройки Identity задают типы claims, используемые в principal текущего пользователя.
        var claimsIdentity = _identityOptions.Value.ClaimsIdentity;

        // FindFirstValue ищет значение claim указанного типа в principal текущего запроса.
        var userIdValue = User.FindFirstValue(claimsIdentity.UserIdClaimType);
        var email = User.FindFirstValue(claimsIdentity.EmailClaimType);

        if (!Guid.TryParse(userIdValue, out var userId) ||
            string.IsNullOrWhiteSpace(email))
        {
            return Unauthorized();
        }

        return Ok(new CurrentUserResponse(userId, email));
    }
}
