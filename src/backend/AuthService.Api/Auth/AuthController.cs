using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using AuthService.Contracts;
using AuthService.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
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

    // SignInManager нужен для проверки пароля и выдачи cookie после успешного входа.
    private readonly SignInManager<Account> _signInManager;

    public AuthController(
        UserManager<Account> userManager,
        IOptions<IdentityOptions> identityOptions,
        SignInManager<Account> signInManager)
    {
        _userManager = userManager;
        _identityOptions = identityOptions;
        _signInManager = signInManager;
    }

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(AuthService.Contracts.RegisterRequest request)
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
            return BadRequest(new { message = "Registration failed." });
        }

        // Регистрация только создает пользователя.
        // Cookie будет выдана отдельно после успешного login через SignInManager.
        return Ok(new
        {
            userId = account.Id,
        });
    }

    // AllowAnonymous позволяет не требовать авторизации для этого метода.
    // Без него ASP.NET Core будет требовать авторизации для всех методов контроллера, если в приложении включена авторизация.
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(AuthService.Contracts.LoginRequest request)
    {
        if (request is null ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return Unauthorized(new { message = "Invalid email or password." });
        }

        // UserManager ищет аккаунт по email в Identity-хранилище
        var account = await _userManager
            .FindByEmailAsync(request.Email)
            .ConfigureAwait(false);

        // Для неизвестного email и неверного пароля возвращаем одинаковый ответ,
        // чтобы не помогать выяснять, зарегистрирован ли адрес.
        if (account is null)
            return Unauthorized(new { message = "Invalid email or password." });

        // Проверяет парль и применяет lockout
        // (вруменная блокировка входа для аккаунта после нескольких неправильных паролей) после неудачных попыток.
        // Этот метод только проверяет вход и не создает cookie.
        var signInResult = await _signInManager
            .CheckPasswordSignInAsync(
                account,
                request.Password,
                lockoutOnFailure: true)
            .ConfigureAwait(false);

        if (!signInResult.Succeeded)
            return Unauthorized(new { message = "Invalid email or password." });

        var claimsIdentityOptions = _identityOptions.Value.ClaimsIdentity;

        // SecutiryStampValidator ищет claim по SecurityStampClaimType.
        // Берем stamp через UserManager, чтобы тип и значение соответствовали Identity.
        // SecurityStamp - сохраненная у Identity-пользователя случайная строка,
        // которая Identity использует для проверки и отзыва уже выданных сессий.
        // Например, смена пароля может изменить stamp, и старые cookie должны перестать считаться действительным.
        var securityStamp = await _userManager
            .GetSecurityStampAsync(account)
            .ConfigureAwait(false);

        // Claim - одно утверждение о пользователе, например "email такой-то" или "ID такой-то"
        var claims = new List<Claim>
        {
            new(claimsIdentityOptions.UserIdClaimType, account.Id.ToString()),
            new(claimsIdentityOptions.EmailClaimType, account.Email!),
            new(claimsIdentityOptions.UserNameClaimType, account.UserName!),
            new(claimsIdentityOptions.SecurityStampClaimType, securityStamp),
        };

        // IsPersistent создает cookie, которая переживает закрытие вкладки и браузера.
        // Срок жизни берется из ConfigureApplicatonCookie.
        var authenticationProperties = new AuthenticationProperties
        {
            IsPersistent = true,
        };

        // Создает principal  из пользовательскхи claims и передает его Identity cookie-схеме.
        // ClaimsPrincipal - объект текущего пользователя, содержащий однгу или несоклкьок identities;
        // каждая identity содержит набор claims.
        // ClaimsPrincipal (текущий пользователь)
        // └── ClaimsIdentity (аутентифицированная Identity-сессия)
        //     ├── claim: user ID
        //     ├── claim: email
        //     ├── claim: имя
        //     └── claim: security stamp
        // Identity сериализует principal в защищенный ticket cookie.
        // На следующем запросе сервер восстанавливает principal из cookie и помещает его в HttpContext.User.
        await _signInManager
            .SignInWithClaimsAsync(
                account,
                authenticationProperties,
                claims)
            .ConfigureAwait(false);

        return Ok();
    }

    [Authorize]
    [HttpGet("me")]
    public IActionResult GetCurrentUser()
    {
        // Настройки Identity задают типы claims, используемые в principal текущего пользователя.
        var claimsIdentity = _identityOptions.Value.ClaimsIdentity;

        // FindFirstValue ищет значение claim указанного типа в principal текущего запроса.
        var email = User.FindFirstValue(claimsIdentity.EmailClaimType);
        var userIdValue = User.FindFirstValue(claimsIdentity.UserIdClaimType);

        if (!Guid.TryParse(userIdValue, out var userId) ||
            string.IsNullOrWhiteSpace(email))
        {
            return Unauthorized();
        }

        return Ok(new CurrentUserResponse(userId, email));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        // SignOutAsync завершает текущую Identity-сессию и отправляет браузеру
        // инструкцию удалить cookie аутентификации.
        await _signInManager.SignOutAsync().ConfigureAwait(false);

        return Ok();
    }
}
