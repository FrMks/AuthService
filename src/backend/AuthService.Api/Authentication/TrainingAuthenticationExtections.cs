using Microsoft.AspNetCore.Authentication;

namespace AuthService.Api.Authentication;

// Методы регистрации схемы вынесены в extension class, чтобы composition
// root в Program.cs/DependencyInjection.cs оставался коротким и понятным.
// Это инфраструктурный код API, а не часть Application или Domain.
internal static class TrainingAuthenticationExtections
{
    // Имя схемы используется как ключ: по нему ASP.NET Core находит
    // зарегистрированные options и соответствующий handler.
    public const string SchemeName = "Training";

    // Регистрирует ASP.NET Core authentication services, задаёт Training
    // схемой по умолчанию и связывает её с нашим handler.
    public static AuthenticationBuilder AddTrainingAuthentication(this IServiceCollection services)
    {
        return services 
            .AddAuthentication(options =>
            {
                // Authenticate выбирает handler для установления текущего
                // пользователя в HttpContext.User.
                options.DefaultAuthenticateScheme = SchemeName;

                // Challenge определяет ответ для неаутентифицированного
                // пользователя, обратившегося к защищённому endpoint.
                options.DefaultChallengeScheme = SchemeName;

                // Forbid определяет ответ для аутентифицированного, но
                // неразрешённого пользователя.
                options.DefaultForbidScheme = SchemeName;
            })
            // AddScheme связывает имя схемы, тип options и тип handler.
            // После регистрации ASP.NET Core сможет создать handler через DI.
            .AddScheme<
                TrainingAuthenticationOptions,
                TrainingAuthenticationHandler>(
                    SchemeName,
                    options =>
                    {
                        // Для учебного handler credentials находятся в этом
                        // заголовке HTTP-запроса.
                        options.HeaderName = "X-Training-User";
                    });
    }
}
