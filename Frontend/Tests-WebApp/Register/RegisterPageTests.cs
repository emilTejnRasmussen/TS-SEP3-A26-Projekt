using System.Net;
using AngleSharp.Dom;
using DTO;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Tests_WebApp.Fakes;
using WebApp.Components.Pages;
using WebApp.Services;

namespace Tests_WebApp.Register;

// Komponenttest af /register med bUnit. Backend er erstattet af SpyAuthService.
public class RegisterPageTests
{
    private BunitContext ctx = null!;
    private SpyAuthService auth = null!;
    private NavigationManager nav = null!;
    private IRenderedComponent<WebApp.Components.Pages.Register> cut = null!;

    [SetUp]
    public void SetUp()
    {
        ctx = new BunitContext();
        auth = new SpyAuthService();
        ctx.Services.AddSingleton<IAuthService>(auth);
        nav = ctx.Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("/register");
        cut = ctx.Render<WebApp.Components.Pages.Register>();
    }

    [TearDown]
    public void TearDown()
    {
        cut.Dispose();
        ctx.Dispose();
    }

    private string CurrentPath => new Uri(nav.Uri).AbsolutePath;

    private void Fill(string name = "Anna", string email = "anna@example.com", string password = "Test1234")
    {
        cut.Find("#register-name").Change(name);
        cut.Find("#register-email").Change(email);
        cut.Find("#register-password").Change(password);
    }

    private void Submit() => cut.Find("form").Submit();

    private IElement? MessageAt(string inputId) =>
        cut.Find(inputId).ParentElement!.QuerySelector(".validation-message");

    // REG-01
    [Test]
    public void Submit_ValidInput_SendsEnteredValuesOnce()
    {
        // Arrange
        Fill();

        // Act
        Submit();

        // Assert
        Assert.That(auth.RegisterCalls, Has.Count.EqualTo(1));
        Assert.That(auth.RegisterCalls[0].Email, Is.EqualTo("anna@example.com"));
    }

    // REG-01
    [Test]
    public void Submit_ValidInputWithoutReturnUrl_NavigatesToHome()
    {
        // Arrange
        Fill();

        // Act
        Submit();

        // Assert
        Assert.That(CurrentPath, Is.EqualTo("/"));
    }

    // REG-02
    [Test]
    public void Submit_EmailAlreadyInUse_StaysAndShowsError()
    {
        // Arrange
        auth.Responses.Enqueue(() => throw new ApiException("Email is already registered", HttpStatusCode.Conflict, ErrorCodes.EmailTaken));
        Fill();

        // Act
        Submit();

        // Assert
        Assert.That(CurrentPath, Is.EqualTo("/register"));
        Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain("allerede i brug"));
    }

    // Integration: andre backend-fejl vises som dansk tekst, ikke backendens rå besked
    [Test]
    public void Submit_OtherApiError_ShowsDanishMessageNotBackendText()
    {
        // Arrange
        auth.Responses.Enqueue(() => throw new ApiException("Some technical error", HttpStatusCode.BadRequest));
        Fill();

        // Act
        Submit();

        // Assert
        var alert = cut.Find("[role=alert]").TextContent;
        Assert.That(alert, Does.Contain("ikke gyldige"));
        Assert.That(alert, Does.Not.Contain("Some technical error"));
    }

    // ZOMBIES Zero: tom formular
    [Test]
    public void Submit_EmptyForm_ShowsThreeMessagesAndSendsNothing()
    {
        // Act
        Submit();

        // Assert
        Assert.That(cut.FindAll(".validation-message"), Has.Count.EqualTo(3));
        Assert.That(auth.RegisterCalls, Is.Empty);
    }

    // REG-03 / REG-04 / REG-06 / REG-07: fejl vises ved det rigtige felt
    [TestCase("", "anna@example.com", "Test1234", "#register-name", TestName = "REG-03 uden navn")]
    [TestCase("Anna", "", "Test1234", "#register-email", TestName = "REG-04 uden e-mail")]
    [TestCase("Anna", "anna@example.com", "", "#register-password", TestName = "REG-06 uden adgangskode")]
    [TestCase("Anna", "anna@example.com", "1234567", "#register-password", TestName = "REG-07 adgangskode 7 tegn")]
    public void Submit_OneFieldInvalid_ShowsMessageAtFieldAndStays(string name, string email, string password, string field)
    {
        // Arrange
        Fill(name, email, password);

        // Act
        Submit();

        // Assert
        Assert.That(MessageAt(field), Is.Not.Null);
        Assert.That(auth.RegisterCalls, Is.Empty);
        Assert.That(CurrentPath, Is.EqualTo("/register"));
    }

    // REG-07 BVA: 8 tegn er gyldigt
    [Test]
    public void Submit_PasswordOfEightCharacters_IsSent()
    {
        // Arrange
        Fill(password: "12345678");

        // Act
        Submit();

        // Assert
        Assert.That(auth.RegisterCalls, Has.Count.EqualTo(1));
    }

    // REG-05
    [Test]
    public void Submit_InvalidEmailFormat_ShowsMessageAtEmailField()
    {
        // Arrange
        Fill(email: "anna.dk");

        // Act
        Submit();

        // Assert
        Assert.That(MessageAt("#register-email")?.TextContent, Is.EqualTo("Ugyldig email"));
        Assert.That(auth.RegisterCalls, Is.Empty);
    }

    // REG-08
    [Test]
    public void Submit_ServerUnavailable_ShowsErrorAndKeepsInput()
    {
        // Arrange
        auth.Responses.Enqueue(() => throw new HttpRequestException());
        Fill();

        // Act
        Submit();

        // Assert
        Assert.That(cut.Find("[role=alert]").TextContent, Does.Contain("Serveren svarer ikke"));
        Assert.That(cut.Find("#register-email").GetAttribute("value"), Is.EqualTo("anna@example.com"));
        Assert.That(cut.Find("button[type=submit]").HasAttribute("disabled"), Is.False);
    }

    // REG-09
    [Test]
    public void Submit_FailThenCorrectEmail_SecondAttemptNavigatesToReturnUrl()
    {
        // Arrange
        nav.NavigateTo("/register?returnUrl=%2Fevents%2Fcreate");
        auth.Responses.Enqueue(() => throw new ApiException("Email is already registered", HttpStatusCode.Conflict, ErrorCodes.EmailTaken));
        Fill();
        Submit();

        // Act
        cut.Find("#register-email").Change("ny@example.com");
        Submit();

        // Assert
        Assert.That(auth.RegisterCalls.Select(r => r.Email), Is.EqualTo(new[] { "anna@example.com", "ny@example.com" }));
        Assert.That(CurrentPath, Is.EqualTo("/events/create"));
    }

    // REG-10
    [Test]
    public void LoginLink_WithoutReturnUrl_PointsToLoginWithHomeFallback()
    {
        Assert.That(cut.Find("a[href='/login?returnUrl=%2F']").TextContent, Does.Contain("Log ind"));
    }

    [TestCase("/events/create")]
    [TestCase("/events/42?tab=details&from=list#location")]
    public void Submit_ValidInput_PreservesReturnUrl(string returnUrl)
    {
        nav.NavigateTo($"/register?returnUrl={Uri.EscapeDataString(returnUrl)}");
        Fill();

        Submit();

        Assert.That(nav.Uri, Is.EqualTo(new Uri(new Uri(nav.BaseUri), returnUrl).AbsoluteUri));
    }

    [TestCase("https://example.com")]
    [TestCase("//example.com")]
    public void Submit_ExternalReturnUrl_NavigatesToHome(string returnUrl)
    {
        nav.NavigateTo($"/register?returnUrl={Uri.EscapeDataString(returnUrl)}");
        Fill();

        Submit();

        Assert.That(nav.Uri, Is.EqualTo(nav.BaseUri));
    }

    [Test]
    public void LoginLink_PreservesOriginalReturnUrl()
    {
        nav.NavigateTo("/register?returnUrl=%2Fevents%2Fcreate");

        Assert.That(cut.Find("a[href='/login?returnUrl=%2Fevents%2Fcreate']").TextContent,
            Does.Contain("Log ind"));
    }

    // REG-11
    [Test]
    public void PasswordField_IsMasked()
    {
        Assert.That(cut.Find("#register-password").GetAttribute("type"), Is.EqualTo("password"));
    }

    // REG-12
    [Test]
    public void Submit_WhileProcessing_ButtonIsDisabled()
    {
        // Arrange
        var pending = new TaskCompletionSource();
        auth.Responses.Enqueue(() => pending.Task);
        Fill();

        // Act
        Submit();

        // Assert
        Assert.That(cut.Find("button[type=submit]").HasAttribute("disabled"), Is.True);
        pending.SetResult();
    }
}
