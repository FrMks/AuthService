namespace AuthService.Application.Features.Auth;

public interface IAccountRoleAssignment
{
    Task<AssignRoleResult> AssignAsync(Guid accountId, string roleName, CancellationToken cancellationToken);
}

public enum AssignRoleResult
{
    Failed,
    Succeeded,
    InvalidRole,
    AccountNotFound,
    SystemRoleMissing,
    Conflict,
}
