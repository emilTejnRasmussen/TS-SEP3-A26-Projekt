using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Tests_WebApp.Fakes;
using WebApp.Components.Pages;
using WebApp.Services;

namespace Tests_WebApp.Auth;

public class LoginPageTests
{
    private BunitContext ctx = null!;
    private NavigationManager nav = null!;

    [SetUp]
    public void SetUp()
    {
        ctx = new BunitContext();
        ctx.Services.AddSingleton<IAuthService>(new SpyAuthService());
        nav = ctx.Services.GetRequiredService<NavigationManager>();
    }

    [TearDown]
    public void TearDown() => ctx.Dispose();

    [TestCase(null, "/")]
    [TestCase("/events/create", "/events/create")]
    [TestCase("https://example.com", "/")]
    public void Submit_Success_NavigatesToSafeDestination(string? returnUrl, string destination)
    {
        nav.NavigateTo(returnUrl is null ? "/login" : $"/login?returnUrl={Uri.EscapeDataString(returnUrl)}");
        var cut = ctx.Render<Login>();
        cut.Find("input[type=email]").Change("anna@example.com");
        cut.Find("input[type=password]").Change("Test1234");

        cut.Find("form").Submit();

        Assert.That(nav.Uri, Is.EqualTo(new Uri(new Uri(nav.BaseUri), destination).AbsoluteUri));
    }

    [Test]
    public void RegisterLink_PreservesReturnUrl()
    {
        nav.NavigateTo("/login?returnUrl=%2Fevents%2Fcreate");
        var cut = ctx.Render<Login>();

        Assert.That(cut.Find("a").GetAttribute("href"),
            Is.EqualTo("/register?returnUrl=%2Fevents%2Fcreate"));
    }
}
