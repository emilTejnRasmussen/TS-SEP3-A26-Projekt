using System.Net;
using DTO;
using WebApp.Services;

namespace Tests_WebApp.Errors;

public class ErrorMessagesTests
{
    [TestCaseSource(typeof(ErrorCodes), nameof(ErrorCodes.All))]
    public void EveryErrorCode_HasADanishText(string code)
    {
        var text = ErrorMessages.ForField("Title", code);

        Assert.That(text, Is.Not.Empty);
        Assert.That(text, Does.Not.Contain("{"));
        Assert.That(text, Does.Not.Contain("validation."));

        if (code != ErrorCodes.Invalid)
            Assert.That(text, Is.Not.EqualTo(ErrorMessages.ForField("Title", "unknown.code")));
    }

    [Test]
    public void ForField_Required_UsesDanishFieldName()
    {
        Assert.That(ErrorMessages.ForField("Name", ErrorCodes.Required), Is.EqualTo("Navn er påkrævet"));
        Assert.That(ErrorMessages.ForField("ShortDescription", ErrorCodes.Required), Is.EqualTo("Kort beskrivelse er påkrævet"));
    }

    [Test]
    public void ForField_CodeWithArgument_FillsInTheArgument()
    {
        Assert.That(
            ErrorMessages.ForField("Password", ErrorCodes.With(ErrorCodes.MinLength, 8)),
            Is.EqualTo("Password skal være mindst 8 tegn"));
    }

    [Test]
    public void ForField_UnknownMessage_FallsBackToInvalid()
    {
        Assert.That(
            ErrorMessages.ForField("MaxParticipants", "The MaxParticipants field must be a number."),
            Is.EqualTo("Max deltagere er ugyldig"));
    }

    [Test]
    public void For_KnownCode_GivesDanishTextForThatCode()
    {
        var e = new ApiException("Email is already registered", HttpStatusCode.Conflict, ErrorCodes.EmailTaken);

        Assert.That(ErrorMessages.For(e), Does.StartWith("E-mailen er allerede i brug"));
    }

    [Test]
    public void For_UnknownCode_FallsBackToStatusCode()
    {
        var e = new ApiException("Something new", HttpStatusCode.NotFound, "some.future_code");

        Assert.That(ErrorMessages.For(e), Is.EqualTo("Det, du leder efter, findes ikke."));
    }

    [Test]
    public void For_ValidationFailed_ListsEveryFieldError()
    {
        var errors = new Dictionary<string, string[]>
        {
            ["Name"] = [ErrorCodes.Required],
            ["Password"] = [ErrorCodes.With(ErrorCodes.MinLength, 8)]
        };
        var e = new ApiException("The request contains invalid data.", HttpStatusCode.BadRequest,
            ErrorCodes.ValidationFailed, errors);

        Assert.That(ErrorMessages.For(e), Is.EqualTo("Navn er påkrævet Password skal være mindst 8 tegn"));
    }

    [Test]
    public void For_NeverShowsTheEnglishBackendMessage()
    {
        var e = new ApiException("Sensitive English detail", HttpStatusCode.InternalServerError, ErrorCodes.UnexpectedError);

        Assert.That(ErrorMessages.For(e), Does.Not.Contain("English"));
    }

    [Test]
    public void For_NetworkErrors_AreTranslated()
    {
        Assert.That(ErrorMessages.For(new HttpRequestException()), Does.Contain("Serveren svarer ikke"));
        Assert.That(ErrorMessages.For(new TaskCanceledException()), Does.Contain("ikke i tide"));
    }
}
