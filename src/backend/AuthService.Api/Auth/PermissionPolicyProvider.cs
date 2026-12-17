using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace AuthService.Api.Auth;

// AuthorizationOptions — объект настроек в памяти приложения. ASP.NET Core регистрирует его через
// AddAuthorization() в Program.cs, а DI передаёт сюда через IOptions<AuthorizationOptions>.
// По умолчанию [Authorize] требует аутентификации, а резервная политика не задана.
// Свои именованные политики и другие значения по умолчанию разработчик может задать в AddAuthorization(options => ...).
// Политика — набор требований к доступу. Например, Permission:users.view требует входа и права users.view.
// DefaultAuthorizationPolicyProvider читает эти настройки. Через базовый класс сохраняем поиск обычных
// именованных политик, политику для [Authorize] без имени и резервную политику для эндпоинтов без требований.
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    : DefaultAuthorizationPolicyProvider(options)
{
    public const string Prefix = "Permission:";

    // Например, для проверки права на просмотр списка пользователей policyName будет "Permission:users.view".
    public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        ArgumentNullException.ThrowIfNull(policyName);

        // Обычные именованные политики по-прежнему ищет стандартный провайдер.
        if (!policyName.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return base.GetPolicyAsync(policyName);
        }

        // Из имени вида Permission:users.view получаем действие и создаём требование.
        // Prefix.Length.. означает - скипни длину префикса и возьми все остальное
        var permission = policyName[Prefix.Length..];
        // Собираем политику доступа из двух требований.
        // Для этой политики проверяем JWT по схеме Bearer.
        var policy = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
            // Первое требование пропускает только аутентифицированного пользователя.
            .RequireAuthenticatedUser()
            // Второе требование проверяет PermissionHandler по правам пользователя.
            .AddRequirements(new PermissionRequirement(permission))
            // Build создаёт политику, которую ASP.NET Core применит при проверке доступа.
            .Build();

        return Task.FromResult<AuthorizationPolicy?>(policy);
    }
}
