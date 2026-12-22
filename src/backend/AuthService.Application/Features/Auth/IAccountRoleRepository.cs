namespace AuthService.Application.Features.Auth;

public interface IAccountRoleRepository
{
    Task<RoleChangeResult> AssignAsync(Guid accountId, string roleName, CancellationToken cancellationToken);
    Task<RoleChangeResult> RemoveAsync(Guid accountId, string roleName, CancellationToken cancellationToken);
}

public enum RoleChangeResult
{
    Failed,
    Succeeded,
    InvalidRole,
    AccountNotFound,
    SystemRoleMissing,
    Conflict,
    LastAdministrator,
}
