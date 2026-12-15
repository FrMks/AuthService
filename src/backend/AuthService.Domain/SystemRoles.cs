namespace AuthService.Domain;

/// <summary>
/// Единый источник имён системных ролей AuthService.
/// </summary>
public static class SystemRoles
{
    /// <summary>Базовая роль пользователя с доступом к своему профилю.</summary>
    public const string User = "User";

    /// <summary>Роль сотрудника для доступа к разделу staff.</summary>
    public const string Employee = "Employee";

    /// <summary>Роль модератора для доступа к разделу moderation.</summary>
    public const string Moderator = "Moderator";

    /// <summary>Роль администратора для управления пользователями.</summary>
    public const string Admin = "Admin";
}
