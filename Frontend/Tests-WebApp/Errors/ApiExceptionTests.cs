using System.Net;
using System.Text;
using DTO;
using WebApp.Services;

namespace Tests_WebApp.Errors;

public class ApiExceptionTests
{
    private static HttpResponseMessage Response(HttpStatusCode status, string json) => new(status)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    [Test]
    public void ThrowIfFailedAsync_ApiErrorBody_ReadsCodeMessageAndFieldErrors()
    {
        const string body = """
            {"status":400,"code":"validation.failed","message":"The request contains invalid data.",
             "errors":{"Name":["validation.required"]}}
            """;

        var ex = Assert.ThrowsAsync<ApiException>(
            () => ApiException.ThrowIfFailedAsync(Response(HttpStatusCode.BadRequest, body)));

        Assert.Multiple(() =>
        {
            Assert.That(ex!.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(ex.Code, Is.EqualTo(ErrorCodes.ValidationFailed));
            Assert.That(ex.Message, Is.EqualTo("The request contains invalid data."));
            Assert.That(ex.Errors!["Name"], Is.EqualTo(new[] { ErrorCodes.Required }));
        });
    }

    [Test]
    public void ThrowIfFailedAsync_BodyIsNotAnApiError_HasNoCodeButKeepsStatus()
    {
        var ex = Assert.ThrowsAsync<ApiException>(
            () => ApiException.ThrowIfFailedAsync(Response(HttpStatusCode.BadGateway, "<html>Bad gateway</html>")));

        Assert.Multiple(() =>
        {
            Assert.That(ex!.StatusCode, Is.EqualTo(HttpStatusCode.BadGateway));
            Assert.That(ex.Code, Is.Null);
        });
    }

    [Test]
    public void ThrowIfFailedAsync_Success_DoesNotThrow()
    {
        Assert.DoesNotThrowAsync(() => ApiException.ThrowIfFailedAsync(Response(HttpStatusCode.OK, "{}")));
    }
}
