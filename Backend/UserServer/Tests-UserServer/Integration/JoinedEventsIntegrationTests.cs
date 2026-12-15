using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DTO.Event;
using Grpc.Core;
using Moq;

namespace Tests_UserServer.Integration;

[TestFixture]
public class JoinedEventsIntegrationTests
{
    private const string Url = "/api/v1/Events/joined";
    private const string WaitingListUrl = "/api/v1/Events/waitinglist";

    private UserApiFactory factory = null!;
    private HttpClient client = null!;

    private string? originalJwtKey;
    private string? originalJwtIssuer;
    private string? originalJwtAudience;
    private string? originalGrpcAddress;

    [SetUp]
    public void SetUp()
    {
        originalJwtKey = Environment.GetEnvironmentVariable("Jwt__Key");
        originalJwtIssuer = Environment.GetEnvironmentVariable("Jwt__Issuer");
        originalJwtAudience = Environment.GetEnvironmentVariable("Jwt__Audience");
        originalGrpcAddress = Environment.GetEnvironmentVariable("Grpc__EventServer");

        Environment.SetEnvironmentVariable("Jwt__Key", TestJwtTokenGenerator.SigningKey);
        Environment.SetEnvironmentVariable("Jwt__Issuer", TestJwtTokenGenerator.Issuer);
        Environment.SetEnvironmentVariable("Jwt__Audience", TestJwtTokenGenerator.Audience);
        Environment.SetEnvironmentVariable("Grpc__EventServer", "http://localhost:9090");

        factory = new UserApiFactory();
        client = factory.CreateClient();
    }

    [TearDown]
    public void TearDown()
    {
        client?.Dispose();
        factory?.Dispose();

        Environment.SetEnvironmentVariable("Jwt__Key", originalJwtKey);
        Environment.SetEnvironmentVariable("Jwt__Issuer", originalJwtIssuer);
        Environment.SetEnvironmentVariable("Jwt__Audience", originalJwtAudience);
        Environment.SetEnvironmentVariable("Grpc__EventServer", originalGrpcAddress);
    }

    private void AuthenticateUser(long userId) =>
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtTokenGenerator.GenerateToken(userId));

    private static EventOverviewResponse CreateEvent(long id, DateTime dateTime) =>
        new(id, $"Event {id}", "Short description", "Aarhus", dateTime, EventStatus.Active);

    [Test]
    public async Task WithoutToken_ReturnsUnauthorizedAndDoesNotCallEventServer()
    {
        var response = await client.GetAsync(Url);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        factory.EventClient.Verify(x => x.GetJoinedAsync(It.IsAny<long>()), Times.Never);
    }

    [Test]
    public async Task WithToken_ReturnsOnlyTheCallersEventsSortedServerSide()
    {
        var now = DateTime.Now;
        factory.EventClient
            .Setup(x => x.GetJoinedAsync(42L))
            .ReturnsAsync([
                CreateEvent(1L, now.AddDays(2)),
                CreateEvent(2L, now.AddDays(-3)),
                CreateEvent(3L, now.AddDays(1)),
                CreateEvent(4L, now.AddDays(-1))
            ]);
        AuthenticateUser(42L);

        var response = await client.GetAsync(Url);
        var body = await response.Content.ReadFromJsonAsync<MyEventsResponse>();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body!.UpcomingEvents.Select(e => e.Id), Is.EqualTo(new[] { 3L, 1L }));
            Assert.That(body.PastEvents.Select(e => e.Id), Is.EqualTo(new[] { 4L, 2L }));
        });
        factory.EventClient.Verify(x => x.GetJoinedAsync(42L), Times.Once);
    }

    [Test]
    public async Task WithToken_AndNoJoinedEvents_ReturnsOkWithEmptyLists()
    {
        factory.EventClient.Setup(x => x.GetJoinedAsync(42L)).ReturnsAsync([]);
        AuthenticateUser(42L);

        var response = await client.GetAsync(Url);
        var body = await response.Content.ReadFromJsonAsync<MyEventsResponse>();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body!.UpcomingEvents, Is.Empty);
            Assert.That(body.PastEvents, Is.Empty);
        });
    }

    [Test]
    public async Task WhenEventServerIsUnavailable_ReturnsServiceUnavailable()
    {
        factory.EventClient
            .Setup(x => x.GetJoinedAsync(42L))
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "Event server down")));
        AuthenticateUser(42L);

        var response = await client.GetAsync(Url);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
    }

    [Test]
    public async Task WaitingList_WithoutToken_ReturnsUnauthorizedAndDoesNotCallEventServer()
    {
        var response = await client.GetAsync(WaitingListUrl);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        factory.EventClient.Verify(x => x.GetWaitingListAsync(It.IsAny<long>()), Times.Never);
    }

    [Test]
    public async Task WaitingList_WithToken_ReturnsOnlyUpcomingEventsSoonestFirst()
    {
        var now = DateTime.Now;
        factory.EventClient
            .Setup(x => x.GetWaitingListAsync(42L))
            .ReturnsAsync([
                CreateEvent(1L, now.AddDays(4)),
                CreateEvent(2L, now.AddDays(-1)),
                CreateEvent(3L, now.AddDays(2))
            ]);
        AuthenticateUser(42L);

        var response = await client.GetAsync(WaitingListUrl);
        var body = await response.Content.ReadFromJsonAsync<List<EventOverviewResponse>>();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body!.Select(e => e.Id), Is.EqualTo(new[] { 3L, 1L }));
        });
        factory.EventClient.Verify(x => x.GetWaitingListAsync(42L), Times.Once);
        factory.EventClient.Verify(x => x.GetJoinedAsync(It.IsAny<long>()), Times.Never);
    }
}
