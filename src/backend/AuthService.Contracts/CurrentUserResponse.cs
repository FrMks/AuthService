namespace AuthService.Contracts;

public sealed record CurrentUserResponse(
    Guid Id,
    string Email,
    IList<string> Roles);
