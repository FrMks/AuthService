using System.Security.Claims;
using AuthService.Api.Auth;
using AuthService.Domain;

namespace AuthService.IntegrationTests;

public sealed class CurrentUserTests
{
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
