namespace AuthService.Contracts;

public sealed class RefreshCommand(string token)
{
    public string Token { get; } = token;
}
