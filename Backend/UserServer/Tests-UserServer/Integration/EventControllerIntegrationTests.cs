using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DTO.Event;
using Grpc.Core;
using Moq;

namespace Tests_UserServer.Integration;

[TestFixture]
[NonParallelizable]
public class EventControllerIntegrationTests
{
    private const long EventId = 17;
    private const long UserId = 42;
    private const string Url = "/api/v1/events/17";
    private const string CreateUrl = "/api/v1/events";

    private UserApiFactory factory = null!;
    private HttpClient client = null!;
    private Dictionary<string, string?> originalEnvironment = null!;

    [SetUp]
    public void SetUp()
    {
        var configuration = new Dictionary<string, string>
        {
            ["Jwt__Key"] = TestJwtTokenGenerator.SigningKey,
            ["Jwt__Issuer"] = TestJwtTokenGenerator.Issuer,
            ["Jwt__Audience"] = TestJwtTokenGenerator.Audience,
            ["Grpc__EventServer"] = "http://localhost:9090"
        };

        originalEnvironment = configuration.Keys.ToDictionary(
            key => key, Environment.GetEnvironmentVariable);
        foreach (var (key, value) in configuration)
            Environment.SetEnvironmentVariable(key, value);

        factory = new UserApiFactory();
        client = factory.CreateClient();
    }

    [TearDown]
    public void TearDown()
    {
        client?.Dispose();
        factory?.Dispose();
        foreach (var (key, value) in originalEnvironment)
            Environment.SetEnvironmentVariable(key, value);
    }

    [TestCase(null)]
    [TestCase("invalid-token")]
    public async Task Update_WithoutValidToken_ReturnsUnauthorized(string? token)
    {
        if (token is not null)
            Authenticate(token);

        var response = await client.PutAsJsonAsync(Url, ValidRequest());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        factory.EventClient.VerifyNoOtherCalls();
    }

    [TestCase(null)]
    [TestCase("not-a-user-id")]
    [TestCase("0")]
    [TestCase("-1")]
    [TestCase("9223372036854775808")]
    public async Task Update_WithSignedTokenButInvalidIdentity_ReturnsUnauthorized(string? subject)
    {
        Authenticate(TestJwtTokenGenerator.GenerateTokenWithSubject(subject));

        var response = await client.PutAsJsonAsync(Url, ValidRequest());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        factory.EventClient.VerifyNoOtherCalls();
    }

    [TestCase(1)]
    [TestCase(int.MaxValue)]
    public async Task Update_WithValidRequest_ReturnsUpdatedEvent(int capacity)
    {
        Authenticate(TestJwtTokenGenerator.GenerateToken(UserId));
        var request = ValidRequest();
        request.MaxParticipants = capacity;
        var expected = new EventResponse(EventId, request.Title, request.ShortDescription,
            request.LongDescription, request.Location, capacity, request.DateTime,
            [UserId, 43], EventStatus.Active);

        factory.EventClient
            .Setup(x => x.UpdateEventAsync(EventId, UserId, It.IsAny<UpdateEventRequest>()))
            .ReturnsAsync(expected);

        var response = await client.PutAsJsonAsync(Url, request);
        var actual = await response.Content.ReadFromJsonAsync<EventResponse>();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(actual, Is.Not.Null);
            Assert.That(actual!.Id, Is.EqualTo(EventId));
            Assert.That(actual.Title, Is.EqualTo(request.Title));
            Assert.That(actual.ShortDescription, Is.EqualTo(request.ShortDescription));
            Assert.That(actual.LongDescription, Is.EqualTo(request.LongDescription));
            Assert.That(actual.Location, Is.EqualTo(request.Location));
            Assert.That(actual.MaxParticipants, Is.EqualTo(capacity));
            Assert.That(actual.DateTime, Is.EqualTo(request.DateTime));
            Assert.That(actual.HostIds, Is.EqualTo(expected.HostIds));
            Assert.That(actual.Status, Is.EqualTo(EventStatus.Active));
        });
        factory.EventClient.Verify(x => x.UpdateEventAsync(EventId, UserId,
            It.Is<UpdateEventRequest>(value => value.Title == request.Title
                && value.ShortDescription == request.ShortDescription
                && value.LongDescription == request.LongDescription
                && value.Location == request.Location
                && value.MaxParticipants == capacity
                && value.DateTime == request.DateTime)), Times.Once);
        factory.EventClient.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Update_WithSpoofedBodyIdentity_UsesTokenAndRouteIdentity()
    {
        Authenticate(TestJwtTokenGenerator.GenerateToken(UserId));
        var body = ValidBody();
        body["userId"] = 999;
        body["hostIds"] = new[] { 999L };
        body["eventId"] = 999;
        body["id"] = 999;
        var request = ValidRequest();
        factory.EventClient
            .Setup(x => x.UpdateEventAsync(EventId, UserId, It.IsAny<UpdateEventRequest>()))
            .ReturnsAsync(new EventResponse(EventId, request.Title, request.ShortDescription,
                request.LongDescription, request.Location, request.MaxParticipants,
                request.DateTime, [UserId], EventStatus.Active));

        var response = await client.PutAsJsonAsync(Url, body);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        factory.EventClient.Verify(x => x.UpdateEventAsync(EventId, UserId,
            It.IsAny<UpdateEventRequest>()), Times.Once);
        factory.EventClient.VerifyNoOtherCalls();
    }

    [TestCase("title", "")]
    [TestCase("title", "   ")]
    [TestCase("shortDescription", null)]
    [TestCase("location", "   ")]
    [TestCase("maxParticipants", 0)]
    [TestCase("maxParticipants", -1)]
    [TestCase("dateTime", "not-a-date")]
    public async Task Update_WithInvalidModel_ReturnsBadRequestBeforeGrpc(string field, object? value)
    {
        Authenticate(TestJwtTokenGenerator.GenerateToken(UserId));
        var body = ValidBody();
        body[field] = value;

        var response = await client.PutAsJsonAsync(Url, body);
        var error = await ReadError(response);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(error, Is.Not.Empty);
        });
        factory.EventClient.VerifyNoOtherCalls();
    }

    [TestCase(StatusCode.InvalidArgument, HttpStatusCode.BadRequest)]
    [TestCase(StatusCode.PermissionDenied, HttpStatusCode.Forbidden)]
    [TestCase(StatusCode.NotFound, HttpStatusCode.NotFound)]
    [TestCase(StatusCode.FailedPrecondition, HttpStatusCode.Conflict)]
    [TestCase(StatusCode.Unavailable, HttpStatusCode.ServiceUnavailable)]
    [TestCase(StatusCode.Internal, HttpStatusCode.InternalServerError)]
    [TestCase(StatusCode.DeadlineExceeded, HttpStatusCode.GatewayTimeout)]
    public async Task Update_WithGrpcFailure_MapsHttpStatusAndErrorBody(
        StatusCode grpcStatus, HttpStatusCode expectedStatus)
    {
        Authenticate(TestJwtTokenGenerator.GenerateToken(UserId));
        const string detail = "Event update rejected by EventServer";
        factory.EventClient
            .Setup(x => x.UpdateEventAsync(EventId, UserId, It.IsAny<UpdateEventRequest>()))
            .ThrowsAsync(new RpcException(new Status(grpcStatus, detail)));

        var response = await client.PutAsJsonAsync(Url, ValidRequest());
        var error = await ReadError(response);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(expectedStatus));
            Assert.That(error, Is.Not.Empty);
            if (grpcStatus is StatusCode.InvalidArgument or StatusCode.NotFound
                or StatusCode.FailedPrecondition)
                Assert.That(error, Is.EqualTo(detail));
            else
                Assert.That(error, Does.Not.Contain(detail));
        });
        factory.EventClient.Verify(x => x.UpdateEventAsync(EventId, UserId,
            It.IsAny<UpdateEventRequest>()), Times.Once);
        factory.EventClient.VerifyNoOtherCalls();
    }

    [TestCase(null)]
    [TestCase("invalid-token")]
    public async Task Create_WithoutValidToken_ReturnsUnauthorized(string? token)
    {
        if (token is not null)
            Authenticate(token);

        var response = await client.PostAsJsonAsync(CreateUrl, ValidCreateRequest());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        factory.EventClient.VerifyNoOtherCalls();
    }

    [TestCase(null)]
    [TestCase("not-a-user-id")]
    [TestCase("0")]
    [TestCase("-1")]
    public async Task Create_WithSignedTokenButInvalidIdentity_ReturnsUnauthorized(string? subject)
    {
        Authenticate(TestJwtTokenGenerator.GenerateTokenWithSubject(subject));

        var response = await client.PostAsJsonAsync(CreateUrl, ValidCreateRequest());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        factory.EventClient.VerifyNoOtherCalls();
    }

    [TestCase(1)]
    [TestCase(int.MaxValue)]
    public async Task Create_WithValidRequest_ReturnsCreatedEvent(int capacity)
    {
        Authenticate(TestJwtTokenGenerator.GenerateToken(UserId));
        var request = ValidCreateRequest();
        request.MaxParticipants = capacity;
        var expected = new EventResponse(EventId, request.Title, request.ShortDescription,
            request.LongDescription, request.Location, capacity, request.DateTime,
            [UserId], EventStatus.Active);

        factory.EventClient
            .Setup(x => x.CreateEventAsync(It.IsAny<CreateEventRequest>()))
            .ReturnsAsync(expected);

        var response = await client.PostAsJsonAsync(CreateUrl, request);
        var actual = await response.Content.ReadFromJsonAsync<EventResponse>();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(actual, Is.Not.Null);
            Assert.That(actual!.Id, Is.EqualTo(EventId));
            Assert.That(actual.Title, Is.EqualTo(request.Title));
            Assert.That(actual.ShortDescription, Is.EqualTo(request.ShortDescription));
            Assert.That(actual.LongDescription, Is.EqualTo(request.LongDescription));
            Assert.That(actual.Location, Is.EqualTo(request.Location));
            Assert.That(actual.MaxParticipants, Is.EqualTo(capacity));
            Assert.That(actual.DateTime, Is.EqualTo(request.DateTime));
            Assert.That(actual.HostIds, Is.EqualTo(expected.HostIds));
            Assert.That(actual.Status, Is.EqualTo(EventStatus.Active));
        });
        factory.EventClient.Verify(x => x.CreateEventAsync(
            It.Is<CreateEventRequest>(value => value.Title == request.Title
                && value.ShortDescription == request.ShortDescription
                && value.LongDescription == request.LongDescription
                && value.Location == request.Location
                && value.MaxParticipants == capacity
                && value.DateTime == request.DateTime
                && value.HostIds.SequenceEqual(new[] { UserId }))), Times.Once);
        factory.EventClient.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Create_WithSpoofedHostIds_UsesTokenIdentityAsHost()
    {
        Authenticate(TestJwtTokenGenerator.GenerateToken(UserId));
        var body = ValidCreateBody();
        body["hostIds"] = new[] { 999L, 1000L };
        var request = ValidCreateRequest();
        factory.EventClient
            .Setup(x => x.CreateEventAsync(It.IsAny<CreateEventRequest>()))
            .ReturnsAsync(new EventResponse(EventId, request.Title, request.ShortDescription,
                request.LongDescription, request.Location, request.MaxParticipants,
                request.DateTime, [UserId], EventStatus.Active));

        var response = await client.PostAsJsonAsync(CreateUrl, body);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        factory.EventClient.Verify(x => x.CreateEventAsync(
            It.Is<CreateEventRequest>(value => value.HostIds.SequenceEqual(new[] { UserId }))),
            Times.Once);
        factory.EventClient.VerifyNoOtherCalls();
    }

    [TestCase("title", "")]
    [TestCase("title", "   ")]
    [TestCase("shortDescription", null)]
    [TestCase("location", "   ")]
    [TestCase("maxParticipants", 0)]
    [TestCase("maxParticipants", -1)]
    [TestCase("dateTime", "not-a-date")]
    public async Task Create_WithInvalidModel_ReturnsBadRequestBeforeGrpc(string field, object? value)
    {
        Authenticate(TestJwtTokenGenerator.GenerateToken(UserId));
        var body = ValidCreateBody();
        body[field] = value;

        var response = await client.PostAsJsonAsync(CreateUrl, body);
        var error = await ReadError(response);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(error, Is.Not.Empty);
        });
        factory.EventClient.VerifyNoOtherCalls();
    }

    [TestCase(StatusCode.InvalidArgument, HttpStatusCode.BadRequest)]
    [TestCase(StatusCode.NotFound, HttpStatusCode.NotFound)]
    [TestCase(StatusCode.FailedPrecondition, HttpStatusCode.Conflict)]
    [TestCase(StatusCode.Unavailable, HttpStatusCode.ServiceUnavailable)]
    [TestCase(StatusCode.Internal, HttpStatusCode.InternalServerError)]
    public async Task Create_WithGrpcFailure_MapsHttpStatusAndErrorBody(
        StatusCode grpcStatus, HttpStatusCode expectedStatus)
    {
        Authenticate(TestJwtTokenGenerator.GenerateToken(UserId));
        const string detail = "Event creation rejected by EventServer";
        factory.EventClient
            .Setup(x => x.CreateEventAsync(It.IsAny<CreateEventRequest>()))
            .ThrowsAsync(new RpcException(new Status(grpcStatus, detail)));

        var response = await client.PostAsJsonAsync(CreateUrl, ValidCreateRequest());
        var error = await ReadError(response);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(expectedStatus));
            Assert.That(error, Is.Not.Empty);
            if (grpcStatus is StatusCode.InvalidArgument or StatusCode.NotFound
                or StatusCode.FailedPrecondition)
                Assert.That(error, Is.EqualTo(detail));
            else
                Assert.That(error, Does.Not.Contain(detail));
        });
        factory.EventClient.Verify(x => x.CreateEventAsync(
            It.IsAny<CreateEventRequest>()), Times.Once);
        factory.EventClient.VerifyNoOtherCalls();
    }

    private static CreateEventRequest ValidCreateRequest() => new()
    {
        Title = "New event",
        ShortDescription = "Short description",
        LongDescription = "Long description",
        Location = "Aarhus",
        MaxParticipants = 10,
        DateTime = new DateTime(2030, 1, 1, 18, 30, 0)
    };

    private static Dictionary<string, object?> ValidCreateBody()
    {
        var request = ValidCreateRequest();
        return new Dictionary<string, object?>
        {
            ["title"] = request.Title,
            ["shortDescription"] = request.ShortDescription,
            ["longDescription"] = request.LongDescription,
            ["location"] = request.Location,
            ["maxParticipants"] = request.MaxParticipants,
            ["dateTime"] = request.DateTime
        };
    }

    private void Authenticate(string token) => client.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", token);

    private static UpdateEventRequest ValidRequest() => new()
    {
        Title = "Updated event",
        ShortDescription = "Updated short description",
        LongDescription = "Updated long description",
        Location = "Aarhus",
        MaxParticipants = 10,
        DateTime = new DateTime(2030, 1, 1, 18, 30, 0)
    };

    private static Dictionary<string, object?> ValidBody()
    {
        var request = ValidRequest();
        return new Dictionary<string, object?>
        {
            ["title"] = request.Title,
            ["shortDescription"] = request.ShortDescription,
            ["longDescription"] = request.LongDescription,
            ["location"] = request.Location,
            ["maxParticipants"] = request.MaxParticipants,
            ["dateTime"] = request.DateTime
        };
    }

    private static async Task<string?> ReadError(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("message").GetString();
    }
}
