using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace AuthService.Api.Auth;

internal static class CurrentUserMiddleware
{
    public static void UseCurrentUser(this IApplicationBuilder app)
    {
        // context — HttpContext текущего HTTP-запроса. ASP.NET Core передаёт его в middleware.
        // В нём доступны запрос (Request), ответ (Response), пользователь (User), выбранный эндпоинт
        // и данные, которыми middleware обмениваются в пределах запроса (Features).
        app.Use(async (context, next) =>
        {
            // GetEndpoint возвращает обработчик маршрута, выбранный для HTTP-метода и URL запроса, или null.
            // Metadata хранит настройки маршрута, например атрибуты [Authorize] и политики RequirePermissions.
            // GetOrderedMetadata оставляет только записи IAuthorizeData в порядке их добавления к маршруту.
            // В authorization лежат настройки доступа (например, имена политик), по которым ищем Permission:.
            var authorization = context.GetEndpoint()?.Metadata.GetOrderedMetadata<IAuthorizeData>();
            if (authorization?.Any(data => data.Policy?.StartsWith(
                    PermissionPolicyProvider.Prefix, StringComparison.Ordinal) == true) == true)
            {
                // Схема по умолчанию могла заполнить HttpContext.User из cookie. Для прав проверяем Bearer отдельно.
                var bearer = await context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme).ConfigureAwait(false);
                var currentUser = bearer.Succeeded && bearer.Principal is { } principal
                    ? new CurrentUser(principal)
                    : null;

                // Храним результат проверки в пределах запроса, включая отсутствие валидного JWT.
                context.Features.Set(new CurrentUserFeature(currentUser));
            }

            await next(context).ConfigureAwait(false);
        });
    }
}

internal sealed record CurrentUserFeature(CurrentUser? User);
