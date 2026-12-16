using System.Net;
using System.Text;
using DTO.Event;
using WebApp.Services;

namespace Tests_WebApp.Events;

public class HttpEventServiceCancelTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(request);
    }

    [Test]
    public async Task CancelAsync_PostsWithoutBodyAndReadsUpdatedEvent()
    {
        using var client = new HttpClient(new StubHandler(request =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(request.Method, Is.EqualTo(HttpMethod.Post));
                Assert.That(request.RequestUri!.AbsolutePath, Is.EqualTo("/api/v1/Events/79/cancel-event"));
                Assert.That(request.Content, Is.Null);
                Assert.That(request.Headers.Authorization?.ToString(), Is.EqualTo("Bearer existing-token"));
            });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"id":79,"title":"Fællesspisning","shortDescription":"Mad sammen",
                     "longDescription":"Medbring en ret","location":"Aarhus","maxParticipants":12,
                     "dateTime":"2099-01-01T18:00:00","hostIds":[1,2],"status":"Cancelled"}
                    """, Encoding.UTF8, "application/json")
            });
        })) { BaseAddress = new Uri("http://localhost") };
        client.DefaultRequestHeaders.Authorization = new("Bearer", "existing-token");

        var result = await new HttpEventService(client).CancelAsync(79);

        Assert.Multiple(() =>
        {
            Assert.That(result.Id, Is.EqualTo(79));
            Assert.That(result.Status, Is.EqualTo(EventStatus.Cancelled));
            Assert.That(result.Title, Is.EqualTo("Fællesspisning"));
            Assert.That(result.HostIds, Is.EqualTo(new long[] { 1, 2 }));
        });
    }

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.Conflict)]
    [TestCase(HttpStatusCode.ServiceUnavailable)]
    public void CancelAsync_HttpFailurePreservesStatusForPageHandling(HttpStatusCode status)
    {
        using var client = new HttpClient(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent("""{"error":"Backend cancellation failed"}""")
        }))) { BaseAddress = new Uri("http://localhost") };

        var exception = Assert.ThrowsAsync<ApiException>(() => new HttpEventService(client).CancelAsync(79));

        Assert.That(exception!.StatusCode, Is.EqualTo(status));
    }

    [Test]
    public void CancelAsync_NetworkFailureDoesNotReturnAnUpdatedEvent()
    {
        using var client = new HttpClient(new StubHandler(_ => throw new HttpRequestException("Connection lost")))
            { BaseAddress = new Uri("http://localhost") };

        Assert.ThrowsAsync<HttpRequestException>(() => new HttpEventService(client).CancelAsync(79));
    }

    [Test]
    public void CancelAsync_EmptyResponseDoesNotInventAnUpdatedEvent()
    {
        using var client = new HttpClient(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("null", Encoding.UTF8, "application/json")
        }))) { BaseAddress = new Uri("http://localhost") };

        Assert.ThrowsAsync<ApiException>(() => new HttpEventService(client).CancelAsync(79));
    }
}
