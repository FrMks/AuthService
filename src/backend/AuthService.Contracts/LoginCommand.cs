namespace AuthService.Contracts;

public sealed class LoginCommand(LoginRequest request, bool useJwt)
{
    public LoginRequest Request { get; } = request;
    public bool UseJwt { get; } = useJwt;
}
