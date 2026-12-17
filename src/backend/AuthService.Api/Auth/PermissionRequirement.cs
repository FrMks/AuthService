using Microsoft.AspNetCore.Authorization;

namespace AuthService.Api.Auth;

// Требование хранит имя действия, для которого нужно проверить право.
// IAuthorizationRequirement — интерфейс-маркер ASP.NET Core без методов.
// Он позволяет включить объект в политику, а проверку выполняет PermissionHandler.
public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;
