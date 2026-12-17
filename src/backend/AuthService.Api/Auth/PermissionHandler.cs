using Microsoft.AspNetCore.Authorization;

namespace AuthService.Api.Auth;

public sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);

        // ASP.NET Core передаёт principal, выбранный для текущей проверки авторизации.
        var currentUser = new CurrentUser(context.User);
        if (currentUser.HasPermission(requirement.Permission))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
