using AuthService.Api;
using AuthService.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using AuthService.Infrastructure.Postgres.Persistence;
using AuthService.Application.Features.Auth;
using JasperFx.CodeGeneration.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Shared.Framework.Middlewares;
using Wolverine;
using Microsoft.AspNetCore.Identity;
using AuthService.Domain;

var builder = WebApplication.CreateBuilder(args);

// При локальном запуске берём ключ из .env, если он ещё не задан в конфигурации.
if (builder.Environment.IsDevelopment() &&
    string.IsNullOrWhiteSpace(builder.Configuration["Jwt:SigningKey"]))
{
    var dotenvPath = Path.GetFullPath(
        Path.Combine(builder.Environment.ContentRootPath, "..", "..", "..", ".env"));

    if (File.Exists(dotenvPath))
    {
        const string keyPrefix = "JWT_SIGNING_KEY=";
        await foreach (var line in File.ReadLinesAsync(dotenvPath).ConfigureAwait(false))
        {
            if (line.StartsWith(keyPrefix, StringComparison.Ordinal))
            {
                builder.Configuration["Jwt:SigningKey"] = line[keyPrefix.Length..].Trim();
                break;
            }
        }
    }
}

// Подключаем Serilog как основной провайдер логирования приложения
// Настройки Serilog читаются из appsettings.json и переменных окружения
builder.Host.UseSerilog((context, configuration) =>
{
    configuration
        // Читаем секциб "Serilog" из конфигурации приложения
        .ReadFrom.Configuration(context.Configuration)
        // Добавляем в логи значения из LogContext:
        // TraceId, RequestId и другие свойства запроса
        .Enrich.FromLogContext();
});

builder.Services.AddProgramDependencies(builder.Configuration, builder.Environment);

// Подключаем Wolverine как mediator для command/query сообщений
builder.Host.UseWolverine(options =>
{
    // Handler находится в Application assembly,
    // а не в основном API assembly
    options.ApplicationAssembly = typeof(LoginHandler).Assembly;

    // Если зависимость создаётся фабрикой, Wolverine может получить её из DI.
    options.ServiceLocationPolicy = ServiceLocationPolicy.AllowedButWarn;

    // Пока используем Wolverine только внутри процесса
    // RabbitMQ, очереди и durable messaging пока не включаем
    options.Durability.Mode = DurabilityMode.MediatorOnly;

    // Включаем подробные Wolverine traces для InvokeAsync
    options.InvokeTracing = InvokeTracingMode.Full;
});

// Health checks - это встроенная проверка: "сервис сейчас работает нормально?"
// Например, приложение может быть запущено, но PostgreSQL недоступен. 
// В таком случае процесс жив, но сервис фактически не готов работать
builder.Services
    .AddHealthChecks() // Подключает в приложение систему проверок здоровья.
    .AddDbContextCheck<
        AuthDbContext>( // Добавляем конкретную проверку PostgreSQL через DbContext. Проверка будет пытаться подключиться к БД и выполнить простейший запрос.
        name: "postgres", // Имя проверки, которое будет отображаться в результатах
        tags:
        [
            "ready"
        ]); // Теги нужны для того, чтобы можно было запускать только определённые проверки. Например, мы можем запускать только проверки с тегом "ready", когда сервис запускается в Kubernetes, а проверки с тегом "live" - когда Kubernetes проверяет, что процесс жив и не завис.

// Регистрирует сервисы, которые проверяют правила доступа, заданные через [Authorize].
builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddSingleton<IAuthorizationHandler, PermissionHandler>();

var app = builder.Build();

// Инициализируем системные роли до приёма HTTP-запросов.
await SystemRoleSeeder.SeedAsync(app.Services).ConfigureAwait(false);
await FirstAdminBootstrap.RunAsync(app).ConfigureAwait(false);

// Прокси сохраняют /api, чтобы Path refresh-cookie совпал с URL в браузере.
app.UsePathBase("/api");

using (var scope = app.Services.CreateScope())
{
    // UserManager управляет учётными записями: создаёт пользователей,
    // хэширует и проверяет пароли, меняет email и выполняет сброс пароля.
    scope.ServiceProvider
        .GetRequiredService<UserManager<Account>>();

    // SignInManager отвечает за процесс входа: проверяет пароль,
    // учитывает lockout после неудачных попыток и управляет состоянием входа.
    scope.ServiceProvider
        .GetRequiredService<SignInManager<Account>>();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Глобально обрабатываем непредвиденные исключения.
// Middleware формирует единый формат ошибки и добавляет trace ID
app.UseSharedExceptionHandling();

// Это middleware, который будет перехватывать все необработанные исключения в приложении и логировать их через Serilog.
// Логируем каждый HTTP-запрос через Serilog
// Http-методы, путь, статус ответа и длительность выполнения
app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate =
        "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";

    // EnrichDiagnosticContext позволяет добавлять в лог дополнительные свойства, которые будут доступны в шаблоне сообщения.
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        // TraceIdentifier - это уникальный идентификатор запроса, который генерируется ASP.NET Core для каждого HTTP-запроса. Он полезен для трассировки запросов в логах.
        diagnosticContext.Set(
            "RequestId",
            httpContext.TraceIdentifier);

        // TraceId - это идентификатор трассировки, который может быть использован для корреляции логов между различными сервисами в распределённой системе. В ASP.NET Core он совпадает с TraceIdentifier, но в других системах может быть другим.
        diagnosticContext.Set(
            "TraceId",
            httpContext.TraceIdentifier);
    };
});

// Добавлен потому что используется app.UsePathBase("/api"), чтобы прокси сохраняли /api, а Swagger UI не умеет работать с PathBase. Поэтому Swagger UI будет доступен по /api/swagger.
app.UseRouting();
// Восстанавливает principal из Identity cookie и назначает его в HttpContext.User.
app.UseAuthentication();
app.UseCurrentUser();
// Проверяет [Authorize] по principal, который установил UseAuthentication.
app.UseAuthorization();

app.MapControllers();
// Для списка пользователей проверяем право users.view по Bearer-токену.
app.MapGet("/auth/admin/users", (IAdminUserRepository users, CancellationToken cancellationToken) =>
        users.ListAsync(cancellationToken))
    .RequirePermissions(SystemPermissions.UsersView);
app.MapHealthChecks("/health");

await app.RunAsync().ConfigureAwait(false);
