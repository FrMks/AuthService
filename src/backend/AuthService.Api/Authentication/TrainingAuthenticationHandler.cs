using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using AuthService.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using System.Diagnostics.CodeAnalysis;

namespace AuthService.Api.Authentication;

// Обработчик является адаптером между HTTP-запросом и системой аутентификации
// ASP.NET Core. Он читает credentials из запроса и превращает их в
// ClaimsPrincipal, который затем будет доступен через HttpContext.User.
//
// Обработчик отвечает на вопрос «кто отправил запрос?». Он не отвечает на
// вопрос «имеет ли пользователь право вызвать конкретный endpoint?» — это
// уже задача authorization и атрибута [Authorize].
[SuppressMessage(
    "Design",
    "CA1515",
    Justification = "ASP.NET Core creates the handler through dependency injection and reflection.")]
public sealed class TrainingAuthenticationHandler
    : AuthenticationHandler<TrainingAuthenticationOptions>
{
    private readonly UserManager<Account> _userManager;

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
        UrlEncoder encoder,
        UserManager<Account> userManager)
        : base(options, logger, encoder)
    {
        _userManager = userManager;
    }

    // Этот метод выполняется, когда ASP.NET Core пытается аутентифицировать
    // текущий HTTP-запрос с помощью схемы Training.
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // Сначала читаем стандартный HTTP-заголовок Authorization.
        // Если заголовка нет, этот запрос не содержит credentials для нашей
        // схемы. NoResult отличается от Fail: отсутствие credentials — это
        // ещё не ошибка формата, а просто отсутствие попытки входа.
        if (!Request.Headers.TryGetValue(
                "Authorization",
                out var authorizationHeader))
            return AuthenticateResult.NoResult();

        // Заголовок должен иметь формат, который понимает .NET, например:
        // "Bearer 7f8c...". TryParse разделяет его на Scheme и Parameter.
        // Если структура заголовка повреждена, credentials нельзя безопасно
        // интерпретировать, поэтому возвращаем ошибку аутентификации.
        if (!AuthenticationHeaderValue.TryParse(
            authorizationHeader.ToString(),
            out var authorization))
            return AuthenticateResult.Fail("Authorization header is malformed.");

        // В одном Authorization-заголовке могут использоваться разные схемы:
        // Bearer, Basic и другие. Наш handler предназначен только для Bearer,
        // поэтому не должен принимать credentials другой схемы.
        if (!string.Equals(
                authorization.Scheme,
                "Bearer",
                StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.Fail(
                "Authorization scheme must be Bearer.");
        }

        // После разбора заголовка Parameter содержит значение после слова
        // Bearer. В учебной схеме это не JWT, а обычный идентификатор Account.
        var token = authorization.Parameter;

        // Даже корректно сформированный заголовок может не содержать значения:
        // например, "Authorization: Bearer". Такой credential недействителен.
        if (string.IsNullOrWhiteSpace(token))
            return AuthenticateResult.Fail("Bearer token is empty");

        // Account использует Guid как ключ. TryParse проверяет, что полученное
        // значение действительно является GUID, не создавая исключение.
        // Это plain identifier, а не защищённый production-токен.
        if (!Guid.TryParse(token, out var accountId))
            return AuthenticateResult.Fail("Bearer token must be a valid account identifier.");

        // UserManager обращается к Identity-хранилищу и ищет аккаунт по ID.
        // Операция асинхронная, потому что обычно выполняется запрос к БД.
        var account = await _userManager.FindByIdAsync(accountId.ToString()).ConfigureAwait(false);

        // Наличие корректного GUID ещё не означает, что такой пользователь
        // существует. Неизвестный идентификатор не должен создать identity.
        if (account is null)
            return AuthenticateResult.Fail("User was not found");

        // Даже существующий пользователь может быть отключён без удаления
        // данных. Неактивному аккаунту запрещаем аутентифицироваться.
        if (!account.IsActive)
            return AuthenticateResult.Fail("User is inactive.");

        // Email нужен для claim, который будет доступен через HttpContext.User.
        // Проверяем его до создания ClaimsPrincipal, чтобы не создавать claim
        // с пустым значением.
        if (string.IsNullOrWhiteSpace(account.Email))
            return AuthenticateResult.Fail("User email is missing.");

        // Claim — это утверждение о пользователе в формате «тип + значение».
        // В реальном приложении имя и идентификатор обычно берутся из
        // проверенного токена или из базы данных, а не напрямую из заголовка.
        var claims = new[]
        {
            new Claim(
                ClaimTypes.NameIdentifier,
                account.Id.ToString()),

            new Claim(
                ClaimTypes.Email,
                account.Email!)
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
        return AuthenticateResult.Success(ticket);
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
