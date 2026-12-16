namespace AuthService.Domain;

/// <summary>
/// Матрица прав системных ролей AuthService.
/// </summary>
public static class RolePermissions
{
    /// <summary>
    /// Объединяет права всех указанных ролей без повторов.
    /// Базовая роль User и неизвестные роли не дают дополнительных прав.
    /// </summary>
    public static IReadOnlySet<string> GetPermissions(IEnumerable<string> roles)
    {
        ArgumentNullException.ThrowIfNull(roles);

        var permissions = new HashSet<string>(StringComparer.Ordinal);

        foreach (var role in roles)
        {
            // Сопоставляем точные системные имена с разрешёнными действиями.
            string[] grantedPermissions = role switch
            {
                SystemRoles.User => [],
                SystemRoles.Employee => [SystemPermissions.StaffDashboardView],
                SystemRoles.Moderator => [SystemPermissions.ModerationView],
                SystemRoles.Admin =>
                [
                    SystemPermissions.UsersView,
                    SystemPermissions.UsersManage,
                    SystemPermissions.ModerationView,
                    SystemPermissions.StaffDashboardView,
                ],
                _ => [],
            };

            permissions.UnionWith(grantedPermissions);
        }

        return permissions;
    }
}
