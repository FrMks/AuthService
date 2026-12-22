namespace AuthService.Application.Features.Auth;

public sealed record RemoveRoleCommand(Guid AccountId, string Role);

public static class RemoveRoleHandler
{
    public static Task<RoleChangeResult> HandleAsync(
        RemoveRoleCommand command, IAccountRoleAssignment assignment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(assignment);

        // Снимаем только роли, которыми можно управлять через админку.
        var role = AssignRoleHandler.FindManagedRole(command.Role);
        return role is null
            ? Task.FromResult(RoleChangeResult.InvalidRole)
            : assignment.RemoveAsync(command.AccountId, role, cancellationToken);
    }
}
