using AuthService.Domain;

namespace AuthService.Application.Features.Auth;

public sealed record AssignRoleCommand(Guid AccountId, string Role);

public static class AssignRoleHandler
{
    // Роли, которые можно назначить целевому аккаунту через админку.
    private static readonly string[] AssignableRoles = [SystemRoles.Employee, SystemRoles.Moderator, SystemRoles.Admin];

    public static Task<RoleChangeResult> HandleAsync(
        AssignRoleCommand command, IAccountRoleAssignment assignment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(assignment);

        // Используем системное имя роли независимо от регистра в запросе.
        var role = FindManagedRole(command.Role);
        return role is null
            ? Task.FromResult(RoleChangeResult.InvalidRole)
            : assignment.AssignAsync(command.AccountId, role, cancellationToken);
    }

    internal static string? FindManagedRole(string role) =>
        AssignableRoles.FirstOrDefault(name => string.Equals(name, role, StringComparison.OrdinalIgnoreCase));
}
