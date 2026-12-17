using System.Security.Claims;
using AuthService.Api.Auth;
using AuthService.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace AuthService.IntegrationTests;

public sealed class CurrentUserTests
{
    [Fact]
    public async Task PermissionPolicyChecksRolesAndPreservesNamedPolicies()
    {
        var options = new AuthorizationOptions();
        options.AddPolicy("Existing", policy => policy.RequireClaim("example"));
        var provider = new PermissionPolicyProvider(Options.Create(options));
        Assert.Same(options.GetPolicy("Existing"), await provider.GetPolicyAsync("Existing"));
        Assert.Same(options.DefaultPolicy, await provider.GetDefaultPolicyAsync());

        var policy = await provider.GetPolicyAsync(PermissionPolicyProvider.Prefix + SystemPermissions.UsersManage);
        Assert.NotNull(policy);
        Assert.Equal("Bearer", Assert.Single(policy.AuthenticationSchemes));
        var requirement = Assert.Single(policy.Requirements.OfType<PermissionRequirement>());
        var handler = new PermissionHandler();

        foreach (var role in new[] { SystemRoles.Admin, SystemRoles.User })
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "test"));
            var context = new AuthorizationHandlerContext([requirement], principal, resource: null);
            await handler.HandleAsync(context);
            Assert.Equal(role == SystemRoles.Admin, context.HasSucceeded);
        }
    }

    [Fact]
    public void CombinesPermissionsFromAuthenticatedRolesOnly()
    {
        var bearer = new ClaimsIdentity(
            [new Claim("role", SystemRoles.Employee), new Claim("role", SystemRoles.Moderator)],
            "Bearer", "name", "role");
        var anonymous = new ClaimsIdentity([new Claim(ClaimTypes.Role, SystemRoles.Admin)]);
        var currentUser = new CurrentUser(new ClaimsPrincipal([anonymous, bearer]));

        Assert.True(currentUser.HasPermission(SystemPermissions.StaffDashboardView));
        Assert.True(currentUser.HasPermission(SystemPermissions.ModerationView));
        Assert.False(currentUser.HasPermission(SystemPermissions.UsersManage));
    }
}
