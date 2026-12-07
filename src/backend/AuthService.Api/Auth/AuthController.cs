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

        // CreateAsync сохраняет аккаунт и проверяет пароль по настроенной политике Identity.
        // В отличие от входа, создание аккаунта не выдаёт authentication cookie.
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

        // FindByEmailAsync ищет пользователя в Identity-хранилище по нормализованному email.
        var account = await _userManager
            .FindByEmailAsync(request.Email)
            .ConfigureAwait(false);

        // Для неизвестного email и неверного пароля возвращаем одинаковый ответ,
        // чтобы не помогать выяснять, зарегистрирован ли адрес.
        if (account is null || !account.IsActive)
            return Unauthorized(new { message = "Invalid email or password." });

        // CheckPasswordSignInAsync проверяет пароль и при lockoutOnFailure увеличивает счётчик ошибок,
        // временно блокируя вход после достижения настроенного лимита. Метод сам cookie не выдаёт.
        var signInResult = await _signInManager
            .CheckPasswordSignInAsync(
                account,
                request.Password,
                lockoutOnFailure: true)
            .ConfigureAwait(false);

        if (!signInResult.Succeeded)
            return Unauthorized(new { message = "Invalid email or password." });

        var claimsIdentityOptions = _identityOptions.Value.ClaimsIdentity;

        // SecurityStampValidator читает claim с типом SecurityStampClaimType из cookie и сравнивает его
        // со stamp, сохранённым у пользователя. При несовпадении ранее выданная сессия становится недействительной.
        // Получаем значение через UserManager, чтобы использовать stamp, который Identity хранит для этого аккаунта.
        var securityStamp = await _userManager
            .GetSecurityStampAsync(account)
            .ConfigureAwait(false);

        // Claim — отдельный атрибут пользователя, например идентификатор, email или security stamp.
        var claims = new List<Claim>
        {
            new(claimsIdentityOptions.UserIdClaimType, account.Id.ToString()),
            new(claimsIdentityOptions.EmailClaimType, account.Email!),
            new(claimsIdentityOptions.UserNameClaimType, account.UserName!),
            new(claimsIdentityOptions.SecurityStampClaimType, securityStamp),
        };

        // IsPersistent просит cookie-схему сохранить cookie после закрытия браузера.
        // Её срок действия задаётся в ConfigureApplicationCookie.
        var authenticationProperties = new AuthenticationProperties
        {
            IsPersistent = true,
        };

        // SignInWithClaimsAsync создаёт authentication ticket и передаёт его cookie-схеме Identity.Application.
        // ClaimsPrincipal представляет пользователя и содержит одну или несколько identities;
        // каждая ClaimsIdentity содержит claims — утверждения об этой identity.
        // ClaimsPrincipal (текущий пользователь):
        // └── ClaimsIdentity (аутентифицированная Identity-сессия)
        //     ├── claim: user ID
        //     ├── claim: email
        //     ├── claim: имя
        //     └── claim: security stamp
        // Identity защищает ticket перед выдачей cookie; при следующем запросе middleware восстановит principal
        // из cookie и поместит его в HttpContext.User.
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

        // FindFirstValue читает из ClaimsPrincipal значение claim с указанным типом.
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
