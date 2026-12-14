using System.Net;
using System.Net.Http.Headers;
using GrpcClient;
using Moq;
using Grpc.Core;

namespace Tests_UserServer.Integration;

[TestFixture]
public class ParticipationControllerIntegrationTests
{
    private UserApiFactory factory = null!;
    private HttpClient client = null!;

    private string? originalJwtKey;
    private string? originalJwtIssuer;
    private string? originalJwtAudience;
    private string? originalGrpcAddress;

    [SetUp]
    public void SetUp()
    {
        // Gem eksisterende environment variables.
        originalJwtKey = Environment.GetEnvironmentVariable("Jwt__Key");
        originalJwtIssuer = Environment.GetEnvironmentVariable("Jwt__Issuer");
        originalJwtAudience = Environment.GetEnvironmentVariable("Jwt__Audience");
        originalGrpcAddress = Environment.GetEnvironmentVariable("Grpc__EventServer");

        // Sæt testkonfiguration inden API'et starter.
        Environment.SetEnvironmentVariable(
            "Jwt__Key", TestJwtTokenGenerator.SigningKey);

        Environment.SetEnvironmentVariable(
            "Jwt__Issuer", TestJwtTokenGenerator.Issuer);

        Environment.SetEnvironmentVariable(
            "Jwt__Audience", TestJwtTokenGenerator.Audience);

        Environment.SetEnvironmentVariable(
            "Grpc__EventServer", "http://localhost:9090");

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

    private void AuthenticateUser(long userId)
    {
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                TestJwtTokenGenerator.GenerateToken(userId));
    }

    [Test]
    public async Task Join_WithValidToken_ReturnsOkAndCallsGrpcClient()
    {
        const long eventId = 1;
        const long userId = 42;

        factory.ParticipationClient
            .Setup(x => x.JoinEventAsync(eventId, userId))
            .ReturnsAsync(new ParticipationGrpcResponse(
                eventId, userId, "WAITING_LIST", 3));

        AuthenticateUser(userId);

        var response = await client.PostAsync(
            $"/api/v1/events/{eventId}/join", null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        factory.ParticipationClient.Verify(
            x => x.JoinEventAsync(eventId, userId),
            Times.Once);
    }

    [Test]
    public async Task Cancel_WithValidToken_ReturnsOkAndCallsGrpcClient()
    {
        const long eventId = 1;
        const long userId = 42;

        factory.ParticipationClient
            .Setup(x => x.CancelParticipationAsync(eventId, userId))
            .ReturnsAsync(new ParticipationGrpcResponse(
                eventId, userId, "CANCELLED", 0));

        AuthenticateUser(userId);

        var response = await client.PostAsync(
            $"/api/v1/events/{eventId}/cancel", null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        factory.ParticipationClient.Verify(
            x => x.CancelParticipationAsync(eventId, userId),
            Times.Once);
    }

    [TestCase("join")]
    [TestCase("cancel")]
    public async Task Participation_WithoutToken_ReturnsUnauthorized(string action)
    {
        var response = await client.PostAsync(
            $"/api/v1/events/1/{action}", null);

        Assert.That(
            response.StatusCode,
            Is.EqualTo(HttpStatusCode.Unauthorized));
    }
    
    [TestCase("join")]
    [TestCase("cancel")]
    public async Task Participation_WithCancelledEvent_ReturnsConflict(
        string action)
    {
        const long eventId = 1;
        const long userId = 42;

        var exception = new RpcException(
            new Status(
                StatusCode.FailedPrecondition,
                "Event is cancelled."));

        factory.ParticipationClient
            .Setup(x => x.JoinEventAsync(eventId, userId))
            .ThrowsAsync(exception);

        factory.ParticipationClient
            .Setup(x => x.CancelParticipationAsync(eventId, userId))
            .ThrowsAsync(exception);

        AuthenticateUser(userId);

        var response = await client.PostAsync(
            $"/api/v1/events/{eventId}/{action}", null);

        Assert.That(
            response.StatusCode,
            Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task Join_WithInvalidToken_ReturnsUnauthorized()
    {
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", "invalid-token");

        var response = await client.PostAsync(
            "/api/v1/events/1/join", null);

        Assert.That(
            response.StatusCode,
            Is.EqualTo(HttpStatusCode.Unauthorized));

        factory.ParticipationClient.Verify(
            x => x.JoinEventAsync(It.IsAny<long>(), It.IsAny<long>()),
            Times.Never);
    }
}