namespace AuthService.Domain;

/// <summary>
/// Единый источник имён прав, которые проверяет сервер AuthService.
/// </summary>
public static class SystemPermissions
{
    /// <summary>Просмотр списка пользователей и их ролей.</summary>
    public const string UsersView = "users.view";

    /// <summary>Управление ролями пользователей.</summary>
    public const string UsersManage = "users.manage";

    /// <summary>Просмотр раздела модерации.</summary>
    public const string ModerationView = "moderation.view";

    /// <summary>Просмотр панели сотрудников.</summary>
    public const string StaffDashboardView = "staff.dashboard.view";
}
