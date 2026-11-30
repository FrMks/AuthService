using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Api.Authentication;

// Учебный контроллер нужен для проверки всей цепочки:
// HTTP header -> authentication handler -> ClaimsPrincipal -> [Authorize].
[ApiController]
[Route("api/training")]
internal sealed class TrainingController : ControllerBase
{
    // [Authorize] запускает authentication и разрешает выполнение метода
    // только если итоговый ClaimsPrincipal является аутентифицированным.
    [HttpGet("private")]
    [Authorize]
    public IActionResult Private()
    {
        return Ok(new
        {
            Message = "You are authenticated.",
            // Значение берётся из ClaimTypes.Name.
            UserName = User.Identity?.Name,
            // Для identity, созданной handler, это значение true.
            IsAuthenticated = User.Identity?.IsAuthenticated
        });
    }
}
