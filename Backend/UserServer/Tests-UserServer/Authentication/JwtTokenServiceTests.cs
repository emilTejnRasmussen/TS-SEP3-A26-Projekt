using System.IdentityModel.Tokens.Jwt;
using Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using WebApi.Authentication;

namespace Tests_UserServer.Authentication;

public class JwtTokenServiceTests
{
    private const string Issuer = "test-issuer";
    private const string Audience = "test-audience";
    private const int ExpirationMinutes = 60;

    private static readonly byte[] KeyBytes =
        Enumerable.Repeat((byte)42, 32).ToArray();

    private Dictionary<string, string?> settings = null!;
    private User user = null!;

    [SetUp]
    public void SetUp()
    {
        settings = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = Issuer,
            ["Jwt:Audience"] = Audience,
            ["Jwt:ExpirationMinutes"] = ExpirationMinutes.ToString(),
            ["Jwt:Key"] = Convert.ToBase64String(KeyBytes)
        };

        user = new User("Anna", "anna@example.com")
        {
            HashedPassword = "test-password-hash"
        };
    }

    private JwtTokenService CreateService()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        return new JwtTokenService(configuration);
    }

    private JwtSecurityToken GenerateAndReadToken()
    {
        var token = CreateService().GenerateToken(user);

        return new JwtSecurityTokenHandler().ReadJwtToken(token);
    }

    [Test]
    public void GenerateToken_ValidUser_ReturnsJwt()
    {
        var token = CreateService().GenerateToken(user);

        Assert.Multiple(() =>
        {
            Assert.That(token, Is.Not.Null.And.Not.Empty);
            Assert.That(
                new JwtSecurityTokenHandler().CanReadToken(token),
                Is.True);
        });
    }

    [Test]
    public void GenerateToken_ValidUser_ContainsUserId()
    {
        var token = GenerateAndReadToken();

        Assert.That(token.Subject, Is.EqualTo(user.Id.ToString()));
    }

    [Test]
    public void GenerateToken_ValidUser_ContainsEmail()
    {
        var token = GenerateAndReadToken();

        var email = token.Claims.Single(
            c => c.Type == JwtRegisteredClaimNames.Email);

        Assert.That(email.Value, Is.EqualTo(user.Email));
    }

    [Test]
    public void GenerateToken_ValidUser_ContainsName()
    {
        var token = GenerateAndReadToken();

        var name = token.Claims.Single(
            c => c.Type == JwtRegisteredClaimNames.Name);

        Assert.That(name.Value, Is.EqualTo(user.Name));
    }

    [Test]
    public void GenerateToken_ValidConfiguration_ContainsIssuerAndAudience()
    {
        var token = GenerateAndReadToken();

        Assert.Multiple(() =>
        {
            Assert.That(token.Issuer, Is.EqualTo(Issuer));
            Assert.That(token.Audiences, Does.Contain(Audience));
        });
    }

    [Test]
    public void GenerateToken_ExpiresAfterConfiguredTime()
    {
        var before = DateTime.UtcNow;

        var token = GenerateAndReadToken();

        var after = DateTime.UtcNow;

        Assert.That(
            token.ValidTo,
            Is.InRange(
                before.AddMinutes(ExpirationMinutes).AddSeconds(-1),
                after.AddMinutes(ExpirationMinutes)));
    }

    [Test]
    public void GenerateToken_UsesHmacSha256()
    {
        var token = GenerateAndReadToken();

        Assert.That(
            token.Header.Alg,
            Is.EqualTo(SecurityAlgorithms.HmacSha256));
    }

    [Test]
    public void GenerateToken_HasValidSignature()
    {
        var token = CreateService().GenerateToken(user);

        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = Issuer,

            ValidateAudience = true,
            ValidAudience = Audience,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(KeyBytes),

            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ClockSkew = TimeSpan.Zero
        };

        var handler = new JwtSecurityTokenHandler();

        Assert.DoesNotThrow(() =>
            handler.ValidateToken(token, parameters, out _));
    }

    [Test]
    public void GenerateToken_DoesNotContainPasswordHash()
    {
        var token = GenerateAndReadToken();

        Assert.That(
            token.Claims.Select(c => c.Value),
            Does.Not.Contain(user.HashedPassword));
    }

    [TestCase("Jwt:Issuer")]
    [TestCase("Jwt:Audience")]
    [TestCase("Jwt:ExpirationMinutes")]
    [TestCase("Jwt:Key")]
    public void GenerateToken_MissingConfiguration_ThrowsException(
        string key)
    {
        settings.Remove(key);

        Assert.Throws<InvalidOperationException>(() =>
            CreateService().GenerateToken(user));
    }

    [TestCase("0")]
    [TestCase("-1")]
    [TestCase("invalid")]
    public void GenerateToken_InvalidExpiration_ThrowsException(
        string expiration)
    {
        settings["Jwt:ExpirationMinutes"] = expiration;

        Assert.Throws<InvalidOperationException>(() =>
            CreateService().GenerateToken(user));
    }

    [Test]
    public void GenerateToken_SigningKeyTooShort_ThrowsException()
    {
        settings["Jwt:Key"] =
            Convert.ToBase64String(new byte[16]);

        Assert.Throws<InvalidOperationException>(() =>
            CreateService().GenerateToken(user));
    }

    [Test]
    public void GenerateToken_InvalidBase64Key_ThrowsException()
    {
        settings["Jwt:Key"] = "invalid-base64!";

        Assert.Throws<FormatException>(() =>
            CreateService().GenerateToken(user));
    }
}