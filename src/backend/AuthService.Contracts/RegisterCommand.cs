namespace AuthService.Contracts;

public sealed class RegisterCommand(RegisterRequest request)
{
    public RegisterRequest Request { get; } = request;
}
