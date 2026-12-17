using System.Security.Claims;
using AuthService.Domain;

namespace AuthService.Api.Auth;

/// <summary>
/// Снимок прав пользователя по данным, полученным после аутентификации запроса.
/// </summary>
public sealed class CurrentUser
{
    private readonly IReadOnlySet<string> _permissions;

    // ClaimsPrincipal представляет пользователя запроса и содержит его удостоверения с claims,
    // например идентификатором пользователя и ролями.
    // Конструктор вызывает код авторизации, передавая principal, полученный после проверки JWT или cookie.
    public CurrentUser(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        // Principal относится к одному запросу и может содержать несколько удостоверений пользователя.
        // ClaimsIdentity
        //   AuthenticationType: <set by the authentication handler>
        //   IsAuthenticated: true
        //   NameClaimType: "name"
        //   RoleClaimType: "role"
        //   Claims:
        //      sub   = "01a27e3d-7555-744c-bc9b-7d45aa42ab09"
        //      email = "adminAuthService@gmail.com"
        //      name  = "adminAuthService@gmail.com"
        //      role  = "User"
        //      role  = "Admin"
        var roles = principal.Identities
            // После успешной аутентификации обработчик передаёт удостоверение с заданным AuthenticationType.
            // IsAuthenticated проверяет, что AuthenticationType задан. Удостоверение без ролей тоже проходит фильтр.
            .Where(identity => identity.IsAuthenticated)
            // Из каждого удостоверения берём только claims его типа роли и объединяем их в одну последовательность.
            .SelectMany(identity => identity.FindAll(identity.RoleClaimType))
            // Значение каждого такого claim — имя роли, например Admin.
            .Select(claim => claim.Value);

        _permissions = RolePermissions.GetPermissions(roles);
    }

    // Проверяет конкретное действие по вычисленному набору прав.
    public bool HasPermission(string permission) => _permissions.Contains(permission);
}
