namespace AuthService.Contracts;

public sealed record LoginResult(bool Succeeded, JwtSession? Session = null);
