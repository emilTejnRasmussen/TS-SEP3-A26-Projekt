using System.Net;
using System.Text;
using DTO.Auth;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.DataProtection;
using WebApp.Services;

namespace Tests_WebApp.Register;

// Registrering gemmer tokenet og logger altid brugeren ind automatisk.
public class HttpAuthServiceRegisterTests
{
    private BunitContext ctx = null!;
    private HttpAuthService sut = null!;
    private TokenStore tokens = null!;
    private ProtectedLocalStorage storage = null!;
    private JwtAuthStateProvider authState = null!;
    private bool authenticationChanged;
    private static readonly string Token = "eyJhbGciOiJIUzI1NiJ9." +
        Convert.ToBase64String(Encoding.UTF8.GetBytes("""{"sub":"42","name":"Anna","exp":4102444800}"""))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_') + ".test-signature";

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
    }

    [SetUp]
    public void SetUp()
    {
        ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        storage = new ProtectedLocalStorage(ctx.JSInterop.JSRuntime, new EphemeralDataProtectionProvider());
        tokens = new TokenStore(storage);
        authState = new JwtAuthStateProvider(tokens);
        authenticationChanged = false;
        authState.AuthenticationStateChanged += _ => authenticationChanged = true;
        var client = new HttpClient(new StubHandler(HttpStatusCode.Created, $"{{\"token\":\"{Token}\"}}"))
        {
            BaseAddress = new Uri("http://localhost")
        };
        sut = new HttpAuthService(client, tokens, authState);
    }

    [TearDown]
    public void TearDown() => ctx.Dispose();

    [Test]
    public async Task RegisterAsync_Success_StoresTokenAndAuthenticatesUser()
    {
        // Act
        await sut.RegisterAsync(new RegisterRequest { Name = "Anna", Email = "anna@example.com", Password = "Test1234" });

        // Assert
        Assert.That(ctx.JSInterop.Invocations.Select(i => i.Identifier), Has.One.EndsWith("setItem"));
        Assert.That(await tokens.GetAsync(), Is.EqualTo(Token));
        var state = await authState.GetAuthenticationStateAsync();
        Assert.That(state.User.Identity!.IsAuthenticated, Is.True);
        Assert.That(state.User.Identity.Name, Is.EqualTo("Anna"));
        Assert.That(authenticationChanged, Is.True);
    }

    [Test]
    public void RegisterAsync_Failure_DoesNotStoreTokenOrNotifyAuthentication()
    {
        using var client = new HttpClient(new StubHandler(HttpStatusCode.Conflict,
            """{"error":"E-mailen er allerede i brug"}""")) { BaseAddress = new Uri("http://localhost") };
        var failedService = new HttpAuthService(client, tokens, authState);

        Assert.ThrowsAsync<ApiException>(() => failedService.RegisterAsync(new RegisterRequest
            { Name = "Anna", Email = "anna@example.com", Password = "Test1234" }));

        Assert.That(ctx.JSInterop.Invocations.Select(i => i.Identifier), Has.None.EndsWith("setItem"));
        Assert.That(authenticationChanged, Is.False);
    }

    // Integration: backendens 409 når frontend med statuskoden, så siden kan oversætte den
    [Test]
    public void RegisterAsync_Conflict_ThrowsApiExceptionWithConflictStatus()
    {
        using var client = new HttpClient(new StubHandler(HttpStatusCode.Conflict,
            """{"error":"Email is already registered"}""")) { BaseAddress = new Uri("http://localhost") };
        var failedService = new HttpAuthService(client, tokens, authState);

        var ex = Assert.ThrowsAsync<ApiException>(() => failedService.RegisterAsync(new RegisterRequest
            { Name = "Anna", Email = "anna@example.com", Password = "Test1234" }));

        Assert.That(ex!.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task RegisterAsync_Success_PersistedTokenCanBeLoadedByNewTokenStore()
    {
        await sut.RegisterAsync(new RegisterRequest
            { Name = "Anna", Email = "anna@example.com", Password = "Test1234" });
        var write = ctx.JSInterop.Invocations.Single(i => i.Identifier == "localStorage.setItem");
        var storedValue = (string)write.Arguments[1]!;
        Assert.That(storedValue, Is.Not.EqualTo(Token), "Browser storage should contain the protected token.");
        ctx.JSInterop.Setup<string?>("localStorage.getItem", "authToken").SetResult(storedValue);
        var reloadedTokens = new TokenStore(storage);

        var state = await new JwtAuthStateProvider(reloadedTokens).GetAuthenticationStateAsync();

        Assert.That(await reloadedTokens.GetAsync(), Is.EqualTo(Token));
        Assert.That(state.User.Identity!.IsAuthenticated, Is.True);
        Assert.That(state.User.Identity.Name, Is.EqualTo("Anna"));
    }
}
