using DTO.Auth;
using Entities;
using Exceptions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Service;
using Tests_UserServer.Fakes;

namespace Tests_UserServer.Register;

// Unit: AuthService.RegisterAsync isoleret med fakes. Struktur: AAA + nested Given-scenarier.
public class RegisterUserServiceTests
{
    private FakeUserRepository repo = null!;
    private FakeTokenService tokens = null!;
    private PasswordHasher<User> hasher = null!;
    private AuthService sut = null!;

    [SetUp]
    public void SetUp()
    {
        repo = new FakeUserRepository();
        tokens = new FakeTokenService();
        hasher = new PasswordHasher<User>();
        sut = new AuthService(repo, hasher, tokens, NullLogger<AuthService>.Instance);
    }

    private static RegisterRequest Request(string email = "anna@example.com", string? location = null) => new()
    {
        Name = "Anna",
        Email = email,
        Password = "Test1234",
        Location = location
    };

    private void Seed(string email)
    {
        var user = new User("Eksisterende", email);
        user.HashedPassword = hasher.HashPassword(user, "Test1234");
        repo.Seed(user);
    }

    // REG-01
    [TestFixture]
    public class GivenValidRequest : RegisterUserServiceTests
    {
        [Test]
        public async Task RegisterAsync_ZeroExistingUsers_CreatesOneUser()
        {
            // Act
            await sut.RegisterAsync(Request());

            // Assert
            Assert.That(repo.Users, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task RegisterAsync_OneExistingUserWithOtherEmail_CreatesSecondUser()
        {
            // Arrange
            Seed("bo@example.com");

            // Act
            await sut.RegisterAsync(Request());

            // Assert
            Assert.That(repo.Users, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task RegisterAsync_ManyExistingUsers_AddsExactlyOne()
        {
            // Arrange
            for (var i = 0; i < 50; i++) Seed($"user{i}@example.com");

            // Act
            await sut.RegisterAsync(Request());

            // Assert
            Assert.That(repo.AddCalls, Is.EqualTo(1));
            Assert.That(repo.Users, Has.Count.EqualTo(51));
        }

        [Test]
        public async Task RegisterAsync_ValidRequest_StoresHashNotPlainPassword()
        {
            // Act
            await sut.RegisterAsync(Request());

            // Assert
            var created = repo.Users.Single();
            Assert.That(created.HashedPassword, Is.Not.EqualTo("Test1234"));
            Assert.That(hasher.VerifyHashedPassword(created, created.HashedPassword, "Test1234"),
                Is.Not.EqualTo(PasswordVerificationResult.Failed));
        }

        [TestCase(null)]
        [TestCase("Aarhus")]
        public async Task RegisterAsync_LocationIsOptional_StoresGivenValue(string? location)
        {
            // Act
            await sut.RegisterAsync(Request(location: location));

            // Assert
            Assert.That(repo.Users.Single().Location, Is.EqualTo(location));
        }
    }

    // REG-14
    [TestFixture]
    public class GivenRegisteredUser : RegisterUserServiceTests
    {
        [Test]
        public async Task LoginAsync_WithRegisteredCredentials_ReturnsToken()
        {
            // Arrange
            await sut.RegisterAsync(Request());

            // Act
            var response = await sut.LoginAsync(new LoginRequest { Email = "anna@example.com", Password = "Test1234" });

            // Assert
            Assert.That(response.Token, Is.Not.Empty);
        }
    }

    // REG-02 / REG-09
    [TestFixture]
    public class GivenEmailAlreadyRegistered : RegisterUserServiceTests
    {
        [SetUp]
        public void SeedExisting() => Seed("anna@example.com");

        [Test]
        public void RegisterAsync_DuplicateEmail_ThrowsEmailAlreadyExists()
        {
            Assert.ThrowsAsync<EmailAlreadyExistsException>(() => sut.RegisterAsync(Request()));
        }

        [Test]
        public void RegisterAsync_DuplicateEmail_CreatesNoUserAndNoToken()
        {
            // Act
            Assert.ThrowsAsync<EmailAlreadyExistsException>(() => sut.RegisterAsync(Request()));

            // Assert
            Assert.That(repo.AddCalls, Is.Zero);
            Assert.That(tokens.GenerateCalls, Is.Zero);
        }

        // En afvist registrering må ikke ændre den eksisterende konto.
        [Test]
        public void RegisterAsync_DuplicateEmail_PreservesExistingUser()
        {
            var existing = repo.Users.Single();
            var passwordHash = existing.HashedPassword;
            // Act
            Assert.ThrowsAsync<EmailAlreadyExistsException>(() => sut.RegisterAsync(Request()));

            // Assert
            Assert.That(repo.Users.Single(), Is.SameAs(existing));
            Assert.That(existing.Name, Is.EqualTo("Eksisterende"));
            Assert.That(existing.HashedPassword, Is.EqualTo(passwordHash));
        }

        [Test]
        public async Task RegisterAsync_RetryWithNewEmail_Succeeds()
        {
            // Arrange
            Assert.ThrowsAsync<EmailAlreadyExistsException>(() => sut.RegisterAsync(Request()));

            // Act
            await sut.RegisterAsync(Request(email: "anna2@example.com"));

            // Assert
            Assert.That(repo.Users.Select(u => u.Email), Does.Contain("anna2@example.com"));
        }
    }
}
