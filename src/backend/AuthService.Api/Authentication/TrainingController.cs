using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics.CodeAnalysis;

namespace AuthService.Api.Authentication;

// Учебный контроллер нужен для проверки всей цепочки:
// HTTP header -> authentication handler -> ClaimsPrincipal -> [Authorize].
[ApiController]
[Route("api/training")]
[SuppressMessage(
    "Design",
    "CA1515",
    Justification = "ASP.NET Core discovers controllers through reflection.")]
public sealed class TrainingController : ControllerBase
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
