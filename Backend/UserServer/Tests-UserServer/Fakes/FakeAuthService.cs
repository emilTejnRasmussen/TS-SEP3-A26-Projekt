using DTO.Auth;
using Service.Interface;

namespace Tests_UserServer.Fakes;

public class FakeAuthService : IAuthService
{
    public AuthResponse Response { get; set; } = new("test-token");

    public LoginRequest? LastLoginRequest { get; private set; }

    public int LoginCalls { get; private set; }

    public Exception? Failure { get; set; }

    public Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        LoginCalls++;
        LastLoginRequest = request;

        if (Failure is not null)
        {
            return Task.FromException<AuthResponse>(Failure);
        }

        return Task.FromResult(Response);
    }

    public Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        throw new NotImplementedException();
    }
}