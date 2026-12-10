namespace AuthService.Contracts;

public sealed record JwtLogoutCommand(Guid UserId, Guid SessionId);
