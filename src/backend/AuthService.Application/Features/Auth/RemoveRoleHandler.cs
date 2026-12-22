namespace AuthService.Application.Features.Auth;

public sealed record RemoveRoleCommand(Guid AccountId, string Role);

public static class RemoveRoleHandler
{
    public static Task<RoleChangeResult> HandleAsync(
        RemoveRoleCommand command,
        IAccountRoleRepository repository,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);

        // Employee - Аккаунт теряет право staff.dashboard.view, если его не даёт другая роль.
        // Moderator - Аккаунт теряет право moderation.view, если его не даёт другая роль.
        // Admin - Убираются права, которые давала эта роль. Если это последний администратор, API вернёт 409 Conflict и сохранит роль.
        // User или неизвестная роль - API вернёт 400 Bad Request.
        //
        // Изменение отразится в новом access-токене.
        // Если допустимой роли уже нет у аккаунта, вернётся успех.
        var role = AssignRoleHandler.FindManagedRole(command.Role);
        return role is null
            ? Task.FromResult(RoleChangeResult.InvalidRole)
            : repository.RemoveAsync(command.AccountId, role, cancellationToken);
    }
}
