using System.Security.Claims;
using AuthService.Contracts;
using AuthService.Domain;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Wolverine;

namespace AuthService.Api.Auth;

[ApiController]
[Route("auth")]
public sealed class AuthController(IMessageBus bus, IOptions<IdentityOptions> identityOptions) : ControllerBase
{
    // Имя, по которому сервер записывает и читает cookie.
    private const string RefreshCookieName = "refresh_token";
    // Путь по которому браузер может отправить cookie.
    private const string RefreshPath = "/auth/jwt/refresh";

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        // InvokeAsync находит обработчик RegisterHandler.HandleAsync по параметрам и результату метода
        var result = await bus.InvokeAsync<RegistrationResult>(new RegisterCommand(request), cancellationToken)
            .ConfigureAwait(false);

        return result.UserId is Guid userId
            ? Ok(new { userId })
            : BadRequest(new { message = "Registration failed." });
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(
        LoginRequest request,
        CancellationToken cancellationToken,
        [FromQuery] bool useJwt = false)
    {
        var result = await bus.InvokeAsync<LoginResult>(new LoginCommand(request, useJwt), cancellationToken)
            .ConfigureAwait(false);

        if (!result.Succeeded)
            return Unauthorized(new { message = "Invalid email or password." });

        if (result.Session is not { } session)
            return Ok();

        return IssueJwtResponse(session);
    }

    [AllowAnonymous]
    [HttpPost("jwt/refresh")]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        // Request — текущий HTTP-запрос к refresh. Cookie читаем из его заголовка Cookie.
        // Для обновления access может уже истечь. Сессию подтверждает refresh-cookie.
        if (!Request.Cookies.TryGetValue(RefreshCookieName, out var refresh) ||
            string.IsNullOrWhiteSpace(refresh))
        {
            return Unauthorized();
        }

        var result = await bus.InvokeAsync<RefreshResult>(new RefreshCommand(refresh), cancellationToken)
            .ConfigureAwait(false);

        return result.Session is JwtSession session ? IssueJwtResponse(session) : Unauthorized();
    }

    [Authorize(AuthenticationSchemes = "Identity.Application,Bearer")]
    [HttpGet("me")]
    public async Task<IActionResult> GetCurrentUser([FromServices] UserManager<Account> userManager)
    {
        ArgumentNullException.ThrowIfNull(userManager);

        var claimsIdentity = identityOptions.Value.ClaimsIdentity;
        var email = User.FindFirstValue(claimsIdentity.EmailClaimType);
        var userIdValue = User.FindFirstValue(claimsIdentity.UserIdClaimType);
        if (!Guid.TryParse(userIdValue, out var userId) ||
            string.IsNullOrWhiteSpace(email))
        {
            return Unauthorized();
        }

        var account = await userManager.FindByIdAsync(userId.ToString()).ConfigureAwait(false);
        if (account is null)
        {
            return Unauthorized();
        }

        // Профиль показывает роли, назначенные аккаунту сейчас, из хранилища Identity.
        var roles = await userManager.GetRolesAsync(account).ConfigureAwait(false);
        return Ok(new CurrentUserResponse(userId, email, roles));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new LogoutCommand(), cancellationToken).ConfigureAwait(false);
        return Ok();
    }

    // Для доступа к этому методу запрос должен прйоти аутентификацию по схеме Bearer
    // Клиент отправляет Authorization: Bearer <accessToken>
    // Обработчик Bearer проверяет подпись JWT, срок действия, издателя и получателя.
    // Если проверка проходит, ASP.NET Core заполняет User данными из токена
    // JwtLogout читает из User поля sub и sid, чтобы определить пользователя и цепочку refresh-сессии
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [HttpPost("jwt/logout")]
    public async Task<IActionResult> JwtLogout(CancellationToken cancellationToken)
    {
        // На logout браузер не отправляет refresh-cookie с узким Path.
        // Берём пользователя и цепочку из уже проверенного Bearer JWT.
        if (!Guid.TryParse(User.FindFirstValue("sub"), out var userId) || // sub - кто вышел
            !Guid.TryParse(User.FindFirstValue("sid"), out var sessionId)) // sid - из какого входа
        {
            return Unauthorized();
        }

        await bus.InvokeAsync(new JwtLogoutCommand(userId, sessionId), cancellationToken)
            .ConfigureAwait(false);

        // Для удаления браузеру нужны то же имя и тот же Path, что при выдаче.
        Response.Cookies.Delete(RefreshCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = Request.PathBase.Add(RefreshPath).Value,
        });
        return Ok();
    }

    private OkObjectResult IssueJwtResponse(JwtSession session)
    {
        // no-store запрещает HTTP-кешам сохранять ответ с токенами для повторного использования.
        // Браузер всё равно обрабатывает Set-Cookie: cookie хранится отдельно от HTTP-кеша.
        Response.Headers.CacheControl = "no-store";
        Response.Cookies.Append(RefreshCookieName, session.Refresh, new CookieOptions
        {
            // JavaScript страницы не может прочитать cookie через document.cookie.
            HttpOnly = true,
            // Браузер отправляет cookie по HTTPS. Для localhost возможна особая обработка.
            Secure = true,
            // Браузер не отправляет cookie с межсайтовым POST. Разрешены некоторые переходы верхнего уровня.
            SameSite = SameSiteMode.Lax,
            // Браузер сравнивает Path cookie с путём своего запроса, включая /api, если он есть.
            // Прокси сохраняет /api, а UsePathBase выделяет его в Request.PathBase.
            // Через прокси получаем /api/auth/jwt/refresh, напрямую — /auth/jwt/refresh.
            Path = Request.PathBase.Add(RefreshPath).Value,
            // Expires задаёт срок cookie в хранилище браузера. no-store на него не влияет.
            // Используем дату истечения серверной сессии. Сервер всё равно проверяет срок и отзыв.
            Expires = session.RefreshExpiresAt,
        });

        return Ok(new JwtLoginResponse(session.Access.AccessToken, session.Access.ExpiresAt));
    }
}
