using Microsoft.AspNetCore.Authentication;

namespace AuthService.Api.Authentication;

// Настройки учебной схемы аутентификации.
//
// Options отделены от обработчика, чтобы значения конфигурации не были
// жёстко зашиты в алгоритме аутентификации. ASP.NET Core создаёт и передаёт
// экземпляр этих настроек обработчику через механизм Options.
internal sealed class TrainingAuthenticationOptions
    : AuthenticationSchemeOptions
{
    // Имя HTTP-заголовка, из которого учебная схема получает имя пользователя.
    // В реальной схеме здесь могли бы находиться настройки JWT, API key или
    // другого механизма проверки credentials.
    public string HeaderName { get; set; } = "X-Training-User";
}
