using System.Net;
using DTO;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;
using DTO.Auth;
using Entities;
using Microsoft.EntityFrameworkCore;

namespace Tests_UserServer.Register;

// Integration: vertikalt snit HTTP -> controller -> service -> repository -> database.
public class RegisterUserApiTests
{
    private const string RegisterUrl = "/api/v1/auth/register";
    private const string LoginUrl = "/api/v1/auth/login";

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

    private static object Body(string name = "Anna", string email = "anna@example.com",
        string password = "Test1234", string? location = null) =>
        new { name, email, password, location };

    private Task<HttpResponseMessage> Register(object body) => client.PostAsJsonAsync(RegisterUrl, body);

    private int UserCount() => factory.CreateDbContext().Users.Count();

    // REG-01
    [Test]
    public async Task Register_ValidRequest_Returns201AndStoresUser()
    {
        // Act
        var response = await Register(Body());

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var stored = factory.CreateDbContext().Users.Single();
        Assert.That(stored.Email, Is.EqualTo("anna@example.com"));
        Assert.That(stored.HashedPassword, Is.Not.EqualTo("Test1234"));
    }

    // REG-02
    [Test]
    public async Task Register_DuplicateEmail_Returns409AndCreatesNoUser()
    {
        // Arrange
        await Register(Body());

        // Act
        var response = await Register(Body(name: "Anden"));

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(UserCount(), Is.EqualTo(1));
    }

    // REG-02: klienten får en struktureret fejl, som kan vises ved formularen.
    [Test]
    public async Task Register_DuplicateEmail_ReturnsStructuredErrorWithoutToken()
    {
        // Arrange
        await Register(Body());

        // Act
        var response = await Register(Body());
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(body.RootElement.GetProperty("code").GetString(), Is.EqualTo(ErrorCodes.EmailTaken));
        Assert.That(body.RootElement.GetProperty("message").GetString(), Is.Not.Null.And.Not.Empty);
        Assert.That(body.RootElement.TryGetProperty("token", out _), Is.False);
    }

    [Test]
    public async Task Register_InvalidModel_Returns400WithFieldCodes()
    {
        var response = await Register(Body(name: "", email: "ikke-en-mail", password: "kort"));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = body.RootElement.GetProperty("errors");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(body.RootElement.GetProperty("code").GetString(), Is.EqualTo(ErrorCodes.ValidationFailed));
        Assert.That(errors.GetProperty("Name")[0].GetString(), Is.EqualTo(ErrorCodes.Required));
        Assert.That(errors.GetProperty("Email")[0].GetString(), Is.EqualTo(ErrorCodes.InvalidEmail));
        Assert.That(errors.GetProperty("Password")[0].GetString(), Is.EqualTo(ErrorCodes.With(ErrorCodes.MinLength, 8)));
    }

    // REG-02 boundary: samme e-mail med andre store/små bogstaver
    [TestCase("anna@example.com", "Anna@Example.com")]
    [TestCase("Anna@Example.com", "anna@example.com")]
    public async Task Register_SameEmailDifferentCase_Returns409(string first, string second)
    {
        // Arrange
        await Register(Body(email: first));

        // Act
        var response = await Register(Body(email: second));

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(UserCount(), Is.EqualTo(1));
    }

    // REG-02: fejlsvaret sendes til klienten og må ikke indeholde e-mailen
    [Test]
    public async Task Register_DuplicateEmail_ResponseDoesNotExposeEmail()
    {
        // Arrange
        await Register(Body(email: "anna@example.com"));

        // Act
        var body = await (await Register(Body(email: "anna@example.com"))).Content.ReadAsStringAsync();

        // Assert
        Assert.That(body, Does.Not.Contain("anna@example.com"));
    }

    // REG-14: login virker uanset store/små bogstaver ved registrering
    [Test]
    public async Task Login_MixedCaseAtRegistration_Returns200()
    {
        // Arrange
        await Register(Body(email: "Anna@Example.com"));

        // Act
        var response = await client.PostAsJsonAsync(LoginUrl, new { email = "anna@example.com", password = "Test1234" });

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    // REG-03 til REG-07 (EP): ugyldigt input afvises før databasen
    [TestCase("", "anna@example.com", "Test1234", TestName = "REG-03 uden navn")]
    [TestCase("Anna", "", "Test1234", TestName = "REG-04 uden e-mail")]
    [TestCase("Anna", "anna.dk", "Test1234", TestName = "REG-05 ugyldig e-mail")]
    [TestCase("Anna", "anna@example.com", "", TestName = "REG-06 uden adgangskode")]
    [TestCase("Anna", "anna@example.com", "1234567", TestName = "REG-07 adgangskode 7 tegn")]
    public async Task Register_InvalidInput_Returns400AndCreatesNoUser(string name, string email, string password)
    {
        // Act
        var response = await Register(Body(name, email, password));

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(UserCount(), Is.Zero);
    }

    // REG-07 BVA: 8 tegn er første gyldige værdi
    [Test]
    public async Task Register_PasswordOfEightCharacters_Returns201()
    {
        var response = await Register(Body(password: "12345678"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
    }

    // REG-13: databasekravet testes direkte; dette er ikke en test af samtidige HTTP-requests.
    [Test]
    public void Database_TwoUsersWithSameEmail_IsRejected()
    {
        // Arrange
        var db = factory.CreateDbContext();
        db.Users.Add(new User("Anna", "anna@example.com") { HashedPassword = "x" });
        db.Users.Add(new User("Anna", "anna@example.com") { HashedPassword = "x" });

        // Act + Assert
        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    // REG-14
    [Test]
    public async Task Login_AfterRegister_Returns200WithToken()
    {
        // Arrange
        await Register(Body());

        // Act
        var response = await client.PostAsJsonAsync(LoginUrl, new { email = "anna@example.com", password = "Test1234" });

        // Assert
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.That(auth!.Token, Is.Not.Empty);
    }

    [Test]
    public async Task Register_Success_ReturnsTokenThatGrantsAccessWithoutSeparateLogin()
    {
        var response = await Register(Body());
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.That(auth!.Token, Is.Not.Empty);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/test");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        var protectedResponse = await client.SendAsync(request);

        Assert.That(protectedResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }
}
