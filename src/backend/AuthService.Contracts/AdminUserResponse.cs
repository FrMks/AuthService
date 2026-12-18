namespace AuthService.Contracts;

public sealed record AdminUserResponse(Guid Id, string? Email, IReadOnlyList<string> Roles);
