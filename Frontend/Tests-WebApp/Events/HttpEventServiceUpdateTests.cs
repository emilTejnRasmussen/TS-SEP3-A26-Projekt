using System.Net;
using System.Text;
using System.Text.Json;
using DTO.Event;
using WebApp.Services;

namespace Tests_WebApp.Events;

public class HttpEventServiceUpdateTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(request);
    }

    private static UpdateEventRequest Update() => new()
    {
        Title = "Fællesspisning",
        ShortDescription = "Mad sammen",
        LongDescription = "Medbring en ret",
        Location = "Aarhus",
        MaxParticipants = 12,
        DateTime = new DateTime(2099, 1, 1, 18, 30, 0, DateTimeKind.Unspecified)
    };

    [Test]
    public async Task UpdateAsync_PutsAllSixFieldsWithExistingAuthenticationAndReadsUpdatedEvent()
    {
        using var client = new HttpClient(new StubHandler(async request =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(request.Method, Is.EqualTo(HttpMethod.Put));
                Assert.That(request.RequestUri!.AbsolutePath, Is.EqualTo("/api/v1/Events/80"));
                Assert.That(request.Headers.Authorization?.ToString(), Is.EqualTo("Bearer existing-token"));
            });
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            var root = body.RootElement;
            Assert.Multiple(() =>
            {
                Assert.That(root.EnumerateObject().Select(property => property.Name), Is.EquivalentTo(new[]
                {
                    "title", "shortDescription", "longDescription", "location", "maxParticipants", "dateTime"
                }));
                Assert.That(root.GetProperty("title").GetString(), Is.EqualTo("Fællesspisning"));
                Assert.That(root.GetProperty("shortDescription").GetString(), Is.EqualTo("Mad sammen"));
                Assert.That(root.GetProperty("longDescription").GetString(), Is.EqualTo("Medbring en ret"));
                Assert.That(root.GetProperty("location").GetString(), Is.EqualTo("Aarhus"));
                Assert.That(root.GetProperty("maxParticipants").GetInt32(), Is.EqualTo(12));
                Assert.That(root.GetProperty("dateTime").GetString(), Is.EqualTo("2099-01-01T18:30:00"));
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"id":80,"title":"Fællesspisning","shortDescription":"Mad sammen",
                     "longDescription":"Medbring en ret","location":"Aarhus","maxParticipants":12,
                     "dateTime":"2099-01-01T18:30:00","hostIds":[1,2],"status":"Active"}
                    """, Encoding.UTF8, "application/json")
            };
        })) { BaseAddress = new Uri("http://localhost") };
        client.DefaultRequestHeaders.Authorization = new("Bearer", "existing-token");

        var result = await new HttpEventService(client).UpdateAsync(80, Update());

        Assert.Multiple(() =>
        {
            Assert.That(result.Id, Is.EqualTo(80));
            Assert.That(result.Title, Is.EqualTo("Fællesspisning"));
            Assert.That(result.ShortDescription, Is.EqualTo("Mad sammen"));
            Assert.That(result.LongDescription, Is.EqualTo("Medbring en ret"));
            Assert.That(result.Location, Is.EqualTo("Aarhus"));
            Assert.That(result.MaxParticipants, Is.EqualTo(12));
            Assert.That(result.DateTime, Is.EqualTo(Update().DateTime));
            Assert.That(result.HostIds, Is.EqualTo(new long[] { 1, 2 }));
            Assert.That(result.Status, Is.EqualTo(EventStatus.Active));
        });
    }

    [TestCase(HttpStatusCode.BadRequest)]
    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.Conflict)]
    [TestCase(HttpStatusCode.ServiceUnavailable)]
    [TestCase(HttpStatusCode.InternalServerError)]
    public void UpdateAsync_HttpFailurePreservesStatusForPageHandling(HttpStatusCode status)
    {
        using var client = new HttpClient(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent("""{"error":"Backend update failed"}""")
        }))) { BaseAddress = new Uri("http://localhost") };

        var exception = Assert.ThrowsAsync<ApiException>(() => new HttpEventService(client).UpdateAsync(80, Update()));

        Assert.That(exception!.StatusCode, Is.EqualTo(status));
    }

    [Test]
    public void UpdateAsync_NetworkFailureDoesNotReturnAnUpdatedEvent()
    {
        using var client = new HttpClient(new StubHandler(_ => throw new HttpRequestException("Connection lost")))
            { BaseAddress = new Uri("http://localhost") };

        Assert.ThrowsAsync<HttpRequestException>(() => new HttpEventService(client).UpdateAsync(80, Update()));
    }

    [Test]
    public void UpdateAsync_NullResponseDoesNotInventAnUpdatedEvent()
    {
        using var client = new HttpClient(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("null", Encoding.UTF8, "application/json")
        }))) { BaseAddress = new Uri("http://localhost") };

        Assert.ThrowsAsync<ApiException>(() => new HttpEventService(client).UpdateAsync(80, Update()));
    }
}
