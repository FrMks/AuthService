using System.Security.Claims;
using AuthService.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Wolverine;

namespace AuthService.Api.Auth;

[ApiController]
[Route("auth")]
public sealed class AuthController(IMessageBus bus, IOptions<IdentityOptions> identityOptions) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        // InvokeAsync находит обработчик RegisterHandler.HandleAsync по параметрам и результату метода
        var result = await bus.InvokeAsync<RegistrationResult>(new RegisterCommand(request), cancellationToken)
            .ConfigureAwait(false);

        return result.UserId is Guid userId
            ? Ok(new { userId })
            : BadRequest(new { message = "Registration failed." });
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(
        LoginRequest request,
        CancellationToken cancellationToken,
        [FromQuery] bool useJwt = false)
    {
        var result = await bus.InvokeAsync<LoginResult>(new LoginCommand(request, useJwt), cancellationToken)
            .ConfigureAwait(false);

        if (!result.Succeeded)
            return Unauthorized(new { message = "Invalid email or password." });

        if (result.Session is not { } session)
            return Ok();

        Response.Headers.CacheControl = "no-store";
        Response.Cookies.Append("refresh_token", session.Refresh, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = Request.PathBase.Add("/auth/jwt/refresh").Value,
            Expires = session.RefreshExpiresAt,
        });

        return Ok(new JwtLoginResponse(session.Access.AccessToken, session.Access.ExpiresAt));
    }

    [Authorize(AuthenticationSchemes = "Identity.Application,Bearer")]
    [HttpGet("me")]
    public IActionResult GetCurrentUser()
    {
        var claimsIdentity = identityOptions.Value.ClaimsIdentity;
        var email = User.FindFirstValue(claimsIdentity.EmailClaimType);
        var userIdValue = User.FindFirstValue(claimsIdentity.UserIdClaimType);
        if (!Guid.TryParse(userIdValue, out var userId) ||
            string.IsNullOrWhiteSpace(email))
        {
            return Unauthorized();
        }

        return Ok(new CurrentUserResponse(userId, email));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new LogoutCommand(), cancellationToken).ConfigureAwait(false);
        return Ok();
    }
}
