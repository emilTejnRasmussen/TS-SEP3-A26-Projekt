using System.ComponentModel.DataAnnotations;
using DTO.Auth;

namespace Tests_UserServer.Register;

// Black box på RegisterRequest-reglerne. EP = Equivalence Partitioning, BVA = Boundary Value Analysis.
public class RegisterRequestPartitionTests
{
    private static RegisterRequest Valid() => new()
    {
        Name = "Anna",
        Email = "anna@example.com",
        Password = "Test1234",
        Location = "Aarhus"
    };

    private static IList<ValidationResult> Validate(RegisterRequest request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return results;
    }

    private static bool FailsOn(RegisterRequest request, string property) =>
        Validate(request).Any(r => r.MemberNames.Contains(property));

    [Test]
    public void Validate_AllFieldsValid_HasNoErrors()
    {
        Assert.That(Validate(Valid()), Is.Empty);
    }

    // ZOMBIES: Zero / Many (REG-03, REG-04, REG-06)
    [Test]
    public void Validate_EmptyRequest_FailsOnNameEmailAndPassword()
    {
        // Act
        var failed = Validate(new RegisterRequest()).SelectMany(r => r.MemberNames).ToList();

        // Assert
        Assert.That(failed, Is.SupersetOf(new[] { "Name", "Email", "Password" }));
    }

    // REG-03 EP: tom / kun whitespace = ugyldig
    [TestCase("")]
    [TestCase(" ")]
    [TestCase(null)]
    public void Validate_MissingName_Fails(string? name)
    {
        var request = Valid();
        request.Name = name!;

        Assert.That(FailsOn(request, nameof(RegisterRequest.Name)), Is.True);
    }

    // REG-03 BVA: ét tegn er nok
    [TestCase("A")]
    [TestCase("Anna")]
    public void Validate_NameWithAtLeastOneCharacter_IsAccepted(string name)
    {
        var request = Valid();
        request.Name = name;

        Assert.That(FailsOn(request, nameof(RegisterRequest.Name)), Is.False);
    }

    // REG-04 / REG-05 EP: ugyldige partitioner
    [TestCase("")]
    [TestCase(null)]
    [TestCase("anna.dk")]
    [TestCase("@example.com")]
    [TestCase("anna@")]
    [TestCase("anna@@example.com")]
    public void Validate_InvalidEmail_Fails(string? email)
    {
        var request = Valid();
        request.Email = email!;

        Assert.That(FailsOn(request, nameof(RegisterRequest.Email)), Is.True);
    }

    // REG-05 EP: gyldige partitioner
    [TestCase("anna@example.com")]
    [TestCase("a@b.dk")]
    [TestCase("anna.hansen+kin@via.dk")]
    public void Validate_ValidEmail_IsAccepted(string email)
    {
        var request = Valid();
        request.Email = email;

        Assert.That(FailsOn(request, nameof(RegisterRequest.Email)), Is.False);
    }

    // REG-06 / REG-07 BVA: grænsen ligger mellem 7 og 8
    [TestCase(0, false)]
    [TestCase(1, false)]
    [TestCase(7, false)]
    [TestCase(8, true)]
    [TestCase(9, true)]
    [TestCase(128, true)]
    public void Validate_PasswordLength_RespectsMinimumOfEight(int length, bool expectedValid)
    {
        // Arrange
        var request = Valid();
        request.Password = new string('x', length);

        // Act
        var valid = !FailsOn(request, nameof(RegisterRequest.Password));

        // Assert
        Assert.That(valid, Is.EqualTo(expectedValid));
    }

    // Location er valgfri: alle partitioner er gyldige
    [TestCase(null)]
    [TestCase("")]
    [TestCase("Aarhus")]
    public void Validate_AnyLocation_IsAccepted(string? location)
    {
        var request = Valid();
        request.Location = location;

        Assert.That(Validate(request), Is.Empty);
    }
}
