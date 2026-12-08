using AuthService.Domain;
using AuthService.Infrastructure.Postgres;
using AuthService.Infrastructure.Postgres.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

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
                // Явно фиксируем требования к паролю, чтобы политика не зависела от неявных значений Identity.
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequiredUniqueChars = 1;

                // Блокирует вход на 15 минут после 5 неудачных попыток.
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                // Запрещает создавать несколько аккаунтов с одним email.
                options.User.RequireUniqueEmail = true;

                // Identity использует единые типы claims при создании principal из аккаунта и чтении данных из cookie.
                // `sub` — стандартный claim, однозначно идентифицирующий пользователя.
                options.ClaimsIdentity.UserIdClaimType = "sub";
                options.ClaimsIdentity.EmailClaimType = "email";
                options.ClaimsIdentity.UserNameClaimType = "name";
                // Этот же тип должен использоваться при выдаче cookie и проверке SecurityStampValidator.
                options.ClaimsIdentity.SecurityStampClaimType = "security_stamp";
            })
            // Подключает хранение пользователей и ролей через EF Core и AuthDbContext.
            .AddEntityFrameworkStores<AuthDbContext>()
            // Подключает стандартную генерацию и проверку одноразовых кодов Identity,
            // например для ссылок подтверждения email и сброса пароля.
            .AddDefaultTokenProviders();

        services
            .AddAuthentication()
            .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                // Берём ожидаемого издателя токена из секции Jwt в конфигурации.
                var jwtIssuer = configuration["Jwt:Issuer"];

                // Берём ожидаемого получателя токена из секции Jwt в конфигурации.
                var jwtAudience = configuration["Jwt:Audience"];

                // Оставляем имена claims такими, как они записаны в токене:
                // например, sub не будет автоматически переименован в длинный URI.
                options.MapInboundClaims = false;

                // Задаём правила, по которым Bearer-обработчик решает, доверять ли токену.
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    // Включаем проверку издателя и указываем допустимое значение iss.
                    ValidateIssuer = true,
                    ValidIssuer = jwtIssuer,

                    // Включаем проверку получателя и указываем допустимое значение aud.
                    ValidateAudience = true,
                    ValidAudience = jwtAudience,

                    // Отклоняем токен, если его срок действия завершился.
                    ValidateLifetime = true,

                    // Не добавляем допуск ко времени истечения exp.
                    ClockSkew = TimeSpan.Zero,

                    // Требуем проверять криптографическую подпись токена.
                    // Сам ключ подписи будет добавлен при настройке SigningKey.
                    ValidateIssuerSigningKey = true,

                    // Указываем, какой claim считать именем пользователя в ClaimsPrincipal.
                    NameClaimType = "name",

                    // Указываем тип claim, используемый для проверки ролей.
                    RoleClaimType = "role",
                };
            });

        // ConfigureApplicationCookie настраивает Identity.Application — схему, которая выдаёт
        // cookie сессии и восстанавливает пользователя для защищённых endpoint'ов.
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
