using Microsoft.AspNetCore.Identity;

namespace AuthService.Domain;

/// <summary>
/// Роль, которую можно назначить нескольким пользователям
/// </summary>
public sealed class Role : IdentityRole<Guid>
{
    public Role()
    {
        // Новая роль получает UUIDv7 до сохранения в базе данных.
        Id = Guid.CreateVersion7();
    }
}
