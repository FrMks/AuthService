using System.Security.Claims;
using AuthService.Domain;
using AuthService.Infrastructure.Postgres;
using AuthService.Infrastructure.Postgres.Persistence;
using Microsoft.AspNetCore.Identity;

namespace AuthService.Api;

/// <summary>
/// Composes service registrations for the AuthService API host.
/// </summary>
internal static class ApiServiceCollectionExtensions
{
    public static IServiceCollection AddProgramDependencies(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddPostgresInfrastructure(configuration);

        // Регистрирует UserManager, SignInManager и другие сервисы ASP.NET Core Identity.
        services
            // Регистрирует сервисы Identity:
            // UserManager управляет пользователями: создаёт аккаунты, проверяет пароли,
            // меняет email и сбрасывает пароли.
            // SignInManager выполняет вход, проверяет lockout и управляет входом по паролю
            // или временным двухфакторным кодам.
            .AddIdentity<Account, Role>(options =>
            {
                // Пароль должен содержать не менее 8 символов.
                options.Password.RequiredLength = 8;

                // Блокирует вход на 15 минут после 5 неудачных попыток.
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                // Запрещает создавать несколько аккаунтов с одним email.
                options.User.RequireUniqueEmail = true;

                // Фиксируем единые типы claims (claims это атрибуты, представляющие информацию о пользователе),
                // которые Identity использует при создании
                // principal (principal это объект, представляющий аутентифицированного пользователя)
                // и проверке security stamp (security stamp это уникальное значение, используемое для проверки подлинности сессии) в cookie.
                options.ClaimsIdentity.UserIdClaimType = ClaimTypes.NameIdentifier;
                options.ClaimsIdentity.EmailClaimType = ClaimTypes.Email;
                options.ClaimsIdentity.UserNameClaimType = ClaimTypes.Name;
                // мы задаем собственный тип claim для security stamp, чтобы не использовать стандартный ClaimTypes.Version,
                // который может конфликтовать с другими библиотеками.
                options.ClaimsIdentity.SecurityStampClaimType = "security_stamp";
            })
            // Подключает хранение пользователей и ролей через EF Core и AuthDbContext.
            .AddEntityFrameworkStores<AuthDbContext>()
            // Подключает стандартную генерацию и проверку одноразовых кодов Identity,
            // например для ссылок подтверждения email и сброса пароля.
            .AddDefaultTokenProviders();

        // Настраиваем cookie Identity.Application, которая устанавливает пользователя
        // для [Authorize] и хранит его аутентифицированную сессию между запросами
        services.ConfigureApplicationCookie(options =>
        {
            // HttpOnly запрещает JavaScript читать cookie, снижая риск её кражи через XSS.
            options.Cookie.HttpOnly = true;

            // Lax ограничивает отправку cookie в межсайтовых запросах и помогает снижать риск CSRF.
            options.Cookie.SameSite = SameSiteMode.Lax;

            // В production cookie передаётся только по HTTPS; локальная разработка остаётся доступна по HTTP.
            options.Cookie.SecurePolicy = environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;

            // Срок действия cookie задаёт длительность сессии; семь дней укладываются в требование 1–14 дней.
            options.ExpireTimeSpan = TimeSpan.FromDays(7);

            // Продлевает срок cookie при активности пользователя, пока сессия регулярно используется.
            options.SlidingExpiration = true;

            // API должен сообщать об отсутствии входа статусом 401, а не перенаправлять на HTML-страницу.
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };

            // API должен сообщать об отсутствии прав статусом 403, а не перенаправлять на страницу отказа.
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });


        services.AddControllers();
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();

        return services;
    }
}
