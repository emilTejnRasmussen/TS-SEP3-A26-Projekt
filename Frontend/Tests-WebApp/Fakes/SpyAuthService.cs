using DTO.Auth;
using WebApp.Services;

namespace Tests_WebApp.Fakes;

// Test double: husker kald og lader testen bestemme svaret.
public class SpyAuthService : IAuthService
{
    public List<RegisterRequest> RegisterCalls { get; } = [];
    public Queue<Func<Task>> Responses { get; } = new();

    public Task RegisterAsync(RegisterRequest request)
    {
        RegisterCalls.Add(new RegisterRequest
        {
            Name = request.Name,
            Email = request.Email,
            Password = request.Password,
            Location = request.Location
        });
        return Responses.Count > 0 ? Responses.Dequeue()() : Task.CompletedTask;
    }

    public Task LoginAsync(LoginRequest request) => Task.CompletedTask;
    public Task LogoutAsync() => Task.CompletedTask;
}
