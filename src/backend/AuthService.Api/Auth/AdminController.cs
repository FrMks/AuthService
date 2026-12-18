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
        var result = await bus.InvokeAsync<AssignRoleResult>(new AssignRoleCommand(accountId, role), cancellationToken)
            .ConfigureAwait(false);

        return result switch
        {
            // 200 OK — роль назначена или уже была у аккаунта.
            AssignRoleResult.Succeeded => Ok(),
            // 400 Bad Request — указанную роль нельзя назначить через этот API.
            AssignRoleResult.InvalidRole => BadRequest(new { message = "This role cannot be assigned." }),
            // 404 Not Found — аккаунт с таким ID не найден.
            AssignRoleResult.AccountNotFound => NotFound(new { message = "Account not found." }),
            // 500 Internal Server Error — разрешённая системная роль отсутствует в хранилище Identity.
            AssignRoleResult.SystemRoleMissing => Problem("The requested system role is missing."),
            // 409 Conflict — аккаунт изменился параллельно, и запрос можно повторить.
            AssignRoleResult.Conflict => Conflict(new { message = "The account was updated concurrently. Retry the request." }),
            // 500 Internal Server Error — сервер не смог сохранить назначение роли.
            _ => Problem("The role assignment could not be saved."),
        };
    }
}
