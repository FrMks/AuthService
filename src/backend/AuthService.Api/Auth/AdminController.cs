using AuthService.Application.Features.Auth;
using AuthService.Contracts;
using AuthService.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace AuthService.Api.Auth;

[ApiController]
[Route("auth/admin/users")]
public sealed class AdminController(IMessageBus bus) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = PermissionPolicyProvider.Prefix + SystemPermissions.UsersView)]
    public async Task<ActionResult<IReadOnlyList<AdminUserResponse>>> ListAsync(CancellationToken cancellationToken)
    {
        var users = await bus.InvokeAsync<IReadOnlyList<AdminUserResponse>>(new ListAdminUsersQuery(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(users);
    }

    [HttpPost("{accountId:guid}/roles/{role}")]
    [Authorize(Policy = PermissionPolicyProvider.Prefix + SystemPermissions.UsersManage)]
    public async Task<IActionResult> AssignRoleAsync(Guid accountId, string role, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<RoleChangeResult>(
            new AssignRoleCommand(accountId, role),
            cancellationToken)
            .ConfigureAwait(false);
        return ToRoleResponse(result, removing: false);
    }

    [HttpDelete("{accountId:guid}/roles/{role}")]
    [Authorize(Policy = PermissionPolicyProvider.Prefix + SystemPermissions.UsersManage)]
    public async Task<IActionResult> RemoveRoleAsync(Guid accountId, string role, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<RoleChangeResult>(
            new RemoveRoleCommand(accountId, role),
            cancellationToken)
            .ConfigureAwait(false);
        return ToRoleResponse(result, removing: true);
    }

    private IActionResult ToRoleResponse(RoleChangeResult result, bool removing)
    {
        return result switch
        {
            // 200 OK — состояние роли соответствует запросу.
            RoleChangeResult.Succeeded => Ok(),
            // 400 Bad Request — указанную роль нельзя назначить через этот API.
            RoleChangeResult.InvalidRole => BadRequest(new { message = removing ? "This role cannot be removed." : "This role cannot be assigned." }),
            // 404 Not Found — аккаунт с таким ID не найден.
            RoleChangeResult.AccountNotFound => NotFound(new { message = "Account not found." }),
            // 500 Internal Server Error — разрешённая системная роль отсутствует в хранилище Identity.
            RoleChangeResult.SystemRoleMissing => Problem("The requested system role is missing."),
            // 409 Conflict — аккаунт изменился параллельно, и запрос можно повторить.
            RoleChangeResult.Conflict => Conflict(new { message = "The account was updated concurrently. Retry the request." }),
            // 409 Conflict — снятие роли оставило бы систему без администраторов.
            RoleChangeResult.LastAdministrator => Conflict(new { message = "The last Admin role cannot be removed." }),
            // 500 Internal Server Error — сервер не смог сохранить назначение роли.
            _ => Problem(removing ? "The role removal could not be saved." : "The role assignment could not be saved."),
        };
    }
}
