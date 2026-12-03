using Microsoft.AspNetCore.WebUtilities;
using WebApp.Components.Components;

namespace Tests_WebApp.Auth;

public class AuthNavigationHelperTests
{
    [TestCase(null)]
    [TestCase("")]
    [TestCase("https://example.com")]
    [TestCase("//example.com")]
    [TestCase("/\\example.com")]
    [TestCase("/events\n")]
    [TestCase("events/create")]
    public void GetSafeReturnUrl_InvalidDestination_ReturnsHome(string? destination)
    {
        Assert.That(AuthNavigationHelper.GetSafeReturnUrl(destination), Is.EqualTo("/"));
    }

    [TestCase("/events/create")]
    [TestCase("/events/42?tab=details&from=list#location")]
    public void AuthLinks_PreserveCompleteLocalDestination(string destination)
    {
        foreach (var link in new[]
                 { AuthNavigationHelper.GetLoginUrl(destination), AuthNavigationHelper.GetRegisterUrl(destination) })
        {
            var uri = new Uri(new Uri("http://localhost"), link);
            var query = QueryHelpers.ParseQuery(uri.Query);
            Assert.That(query["returnUrl"].ToString(), Is.EqualTo(destination));
            Assert.That(query, Has.Count.EqualTo(1));
            Assert.That(uri.Fragment, Is.Empty);
        }
    }
}
