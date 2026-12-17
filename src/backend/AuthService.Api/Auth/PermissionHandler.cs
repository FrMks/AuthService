using Microsoft.AspNetCore.Authorization;

namespace AuthService.Api.Auth;

public sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);

        // Для HTTP-политики используем результат проверки Bearer, подготовленный до авторизации.
        var feature = (context.Resource as HttpContext)?.Features.Get<CurrentUserFeature>();
        var currentUser = feature is null ? new CurrentUser(context.User) : feature.User;
        if (currentUser?.HasPermission(requirement.Permission) == true)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
