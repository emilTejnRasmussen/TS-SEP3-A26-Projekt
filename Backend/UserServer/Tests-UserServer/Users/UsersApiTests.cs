using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DTO.Auth;
using Tests_UserServer.Register;

namespace Tests_UserServer.Users;

// Integration: brugeroplysninger må kun hentes af en logget ind bruger og må aldrig indeholde andres e-mail.
public class UsersApiTests
{
    private const string UsersUrl = "/api/v1/users";
    private const string RegisterUrl = "/api/v1/auth/register";

    private UserApiFactory factory = null!;
    private HttpClient client = null!;

    [SetUp]
    public void SetUp()
    {
        factory = new UserApiFactory();
        factory.CreateDbContext();
        client = factory.CreateClient();
    }

    [TearDown]
    public void TearDown()
    {
        client.Dispose();
        factory.Dispose();
    }

    private async Task<string> RegisterAndGetToken(string name, string email)
    {
        var response = await client.PostAsJsonAsync(RegisterUrl,
            new { name, email, password = "Test1234", location = "Horsens" });
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        return auth!.Token;
    }

    private long IdOf(string email) => factory.CreateDbContext().Users.Single(u => u.Email == email).Id;

    private Task<HttpResponseMessage> Get(string url, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client.SendAsync(request);
    }

    [Test]
    public async Task GetSingle_WithoutToken_Returns401()
    {
        await RegisterAndGetToken("Anna", "anna@example.com");

        var response = await Get($"{UsersUrl}/{IdOf("anna@example.com")}", token: null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [TestCase(UsersUrl + "/1")]
    public async Task Get_WithInvalidToken_Returns401(string url)
    {
        var response = await Get(url, token: "not-a-valid-token");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task GetMany_EndpointIsRemoved_Returns404()
    {
        var token = await RegisterAndGetToken("Anna", "anna@example.com");

        var response = await Get(UsersUrl, token);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task GetSingle_AuthenticatedOtherUser_DoesNotContainEmail()
    {
        await RegisterAndGetToken("Bo", "bo@example.com");
        var token = await RegisterAndGetToken("Anna", "anna@example.com");

        var response = await Get($"{UsersUrl}/{IdOf("bo@example.com")}", token);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body, Does.Contain("Bo"));
            Assert.That(body, Does.Not.Contain("bo@example.com"));
            Assert.That(body, Does.Not.Contain("email").IgnoreCase);
            Assert.That(body, Does.Not.Contain("password").IgnoreCase);
        });
    }
}
