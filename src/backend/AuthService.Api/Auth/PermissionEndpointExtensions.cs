namespace AuthService.Api.Auth;

public static class PermissionEndpointExtensions
{
    // TBuilder — конкретный тип построителя маршрута или группы маршрутов.
    // Ограничение IEndpointConventionBuilder позволяет добавлять к маршрутам политики.
    // this перед builder делает метод расширением: его можно вызвать через точку на построителе.
    // Возвращаем тот же тип TBuilder, чтобы после вызова можно было продолжать настройку маршрута.
    // Пример для будущего Admin API: app.MapGet("/auth/admin/users", handler).RequirePermissions(SystemPermissions.UsersView).
    // Расширение переводит имена прав в имена политик, чтобы при настройке маршрута указывать только права.
    public static TBuilder RequirePermissions<TBuilder>(this TBuilder builder, params string[] permissions)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(permissions);
        if (permissions.Length == 0)
        {
            throw new ArgumentException("At least one permission is required.", nameof(permissions));
        }

        // Для каждого права добавляем именованную политику. Доступ требует выполнения всех политик.
        var policyNames = new string[permissions.Length];
        for (var index = 0; index < permissions.Length; index++)
        {
            var permission = permissions[index];
            ArgumentException.ThrowIfNullOrWhiteSpace(permission);
            policyNames[index] = PermissionPolicyProvider.Prefix + permission;
        }

        return builder.RequireAuthorization(policyNames);
    }
}
