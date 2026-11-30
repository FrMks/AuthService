using Microsoft.AspNetCore.Authentication;
using System.Diagnostics.CodeAnalysis;

namespace AuthService.Api.Authentication;

// Настройки учебной схемы аутентификации.
//
// Options отделены от обработчика, чтобы значения конфигурации не были
// жёстко зашиты в алгоритме аутентификации. ASP.NET Core создаёт и передаёт
// экземпляр этих настроек обработчику через механизм Options.
[SuppressMessage(
    "Design",
    "CA1515",
    Justification = "ASP.NET Core creates authentication options through its framework registration.")]
public sealed class TrainingAuthenticationOptions
    : AuthenticationSchemeOptions
{
}
