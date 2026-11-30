using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace AuthService.Api.Authentication;

// Обработчик является адаптером между HTTP-запросом и системой аутентификации
// ASP.NET Core. Он читает credentials из запроса и превращает их в
// ClaimsPrincipal, который затем будет доступен через HttpContext.User.
//
// Обработчик отвечает на вопрос «кто отправил запрос?». Он не отвечает на
// вопрос «имеет ли пользователь право вызвать конкретный endpoint?» — это
// уже задача authorization и атрибута [Authorize].
internal sealed class TrainingAuthenticationHandler
    : AuthenticationHandler<TrainingAuthenticationOptions>
{
    // IOptionsMonitor позволяет ASP.NET Core получать настройки конкретной
    // именованной схемы и при необходимости обновлять их во время работы.
    // ILoggerFactory используется базовым классом для диагностических логов.
    // UrlEncoder нужен базовому классу для схем, которые формируют URL при
    // challenge (например, перенаправляют пользователя на страницу входа).
    // Наша учебная схема сама UrlEncoder не использует, но обязана передать
    // его в конструктор AuthenticationHandler.
    public TrainingAuthenticationHandler(
        IOptionsMonitor<TrainingAuthenticationOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
        
    }

    // Этот метод выполняется, когда ASP.NET Core пытается аутентифицировать
    // текущий HTTP-запрос с помощью схемы Training.
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // NoResult означает: credentials этой схемы в запросе отсутствуют.
        // Это не обязательно ошибка — другая схема ещё могла бы обработать
        // запрос, если приложение использует несколько схем.
        if (!Request.Headers.TryGetValue(
                Options.HeaderName,
                out var userName))
            return Task.FromResult(AuthenticateResult.NoResult());
        
        // Fail означает: credentials были переданы, но не прошли проверку.
        // В учебном примере проверка простая — имя не должно быть пустым.
        if (string.IsNullOrWhiteSpace(userName))
            return Task.FromResult(AuthenticateResult.Fail("User name is empty"));

        // Claim — это утверждение о пользователе в формате «тип + значение».
        // В реальном приложении имя и идентификатор обычно берутся из
        // проверенного токена или из базы данных, а не напрямую из заголовка.
        var claims = new[]
        {
            // Name используется, например, свойством User.Identity.Name.
            new Claim(ClaimTypes.Name, userName.ToString()),
            // NameIdentifier — стабильный идентификатор пользователя. Здесь
            // используется имя только для упрощения учебного примера; в
            // рабочем коде это обычно ID аккаунта из базы данных.
            new Claim(ClaimTypes.NameIdentifier, userName.ToString()),
            // Role используется системой авторизации для проверки ролей.
            new Claim(ClaimTypes.Role, "Student")
        };

        // ClaimsIdentity группирует claims и отмечает, какой scheme создал
        // identity. Наличие Scheme.Name позволяет IsAuthenticated быть true.
        var identity = new ClaimsIdentity(
            claims,
            Scheme.Name);

        // ClaimsPrincipal может содержать одну или несколько identities и
        // является стандартным представлением текущего пользователя в .NET.
        var principal = new ClaimsPrincipal(identity);

        // AuthenticationTicket связывает principal с конкретной схемой.
        // Именно ticket возвращается системе аутентификации при успехе.
        var ticket = new AuthenticationTicket(
            principal,
            Scheme.Name);

        // Success сообщает ASP.NET Core, что пользователь успешно
        // аутентифицирован. После этого principal попадёт в HttpContext.User.
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    // Challenge вызывается, когда endpoint требует аутентификацию, но
    // пользователь не аутентифицирован. Для API обычно возвращают 401,
    // тогда как cookie-схема часто делает redirect на страницу входа.
    protected override Task HandleChallengeAsync(
        AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;

        return Task.CompletedTask;
    }

    // Forbid вызывается, когда пользователь уже аутентифицирован, но ему
    // запрещён доступ к ресурсу. Поэтому результатом является 403, а не 401.
    protected override Task HandleForbiddenAsync(
        AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;

        return Task.CompletedTask;
    }
}
