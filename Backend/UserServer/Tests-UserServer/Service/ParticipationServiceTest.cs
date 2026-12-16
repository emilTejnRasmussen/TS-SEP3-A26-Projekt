using DTO.Participation;
using GrpcClient;
using NUnit.Framework;

namespace Tests_UserServer.Service;

[TestFixture]
public class ParticipationServiceTests
{
    private FakeParticipationGrpcClient _grpcClient = null!;
    private global::Service.ParticipationService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _grpcClient = new FakeParticipationGrpcClient();
        _service = new global::Service.ParticipationService(_grpcClient);
    }

    [Test]
    public async Task JoinAsync_CallsGrpcClientWithCorrectIds()
    {
        // Arrange
        const long eventId = 15;
        const long userId = 42;

        _grpcClient.JoinResponse = new ParticipationGrpcResponse(
            eventId,
            userId,
            "SIGNED_UP",
            0
        );

        // Act
        await _service.JoinAsync(eventId, userId);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(_grpcClient.JoinCalls, Is.EqualTo(1));
            Assert.That(_grpcClient.LastEventId, Is.EqualTo(eventId));
            Assert.That(_grpcClient.LastUserId, Is.EqualTo(userId));
        });
    }

    [Test]
    public async Task JoinAsync_ReturnsMappedParticipationResponse()
    {
        // Arrange
        _grpcClient.JoinResponse = new ParticipationGrpcResponse(
            15,
            42,
            "WAITING_LIST",
            3
        );

        // Act
        var response = await _service.JoinAsync(15, 42);

        // Assert
        Assert.That(response, Is.EqualTo(
            new ParticipationResponse(15, "WAITING_LIST", 3)
        ));
    }

    [Test]
    public async Task JoinAsync_PropagatesGrpcException()
    {
        // Arrange
        _grpcClient.Failure = new InvalidOperationException("gRPC failure");

        // Act & Assert
        Assert.ThrowsAsync<InvalidOperationException>(
            async () => await _service.JoinAsync(15, 42)
        );
    }

    [Test]
    public async Task CancelAsync_CallsGrpcClientWithCorrectIds()
    {
        // Arrange
        const long eventId = 15;
        const long userId = 42;

        _grpcClient.CancelResponse = new ParticipationGrpcResponse(
            eventId,
            userId,
            "CANCELLED",
            0
        );

        // Act
        await _service.CancelAsync(eventId, userId);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(_grpcClient.CancelCalls, Is.EqualTo(1));
            Assert.That(_grpcClient.LastEventId, Is.EqualTo(eventId));
            Assert.That(_grpcClient.LastUserId, Is.EqualTo(userId));
        });
    }

    [Test]
    public async Task CancelAsync_ReturnsMappedParticipationResponse()
    {
        // Arrange
        _grpcClient.CancelResponse = new ParticipationGrpcResponse(
            15,
            42,
            "CANCELLED",
            0
        );

        // Act
        var response = await _service.CancelAsync(15, 42);

        // Assert
        Assert.That(response, Is.EqualTo(
            new ParticipationResponse(15, "CANCELLED", 0)
        ));
    }

    [Test]
    public void CancelAsync_PropagatesGrpcException()
    {
        // Arrange
        _grpcClient.Failure = new InvalidOperationException("gRPC failure");

        // Act & Assert
        Assert.ThrowsAsync<InvalidOperationException>(
            async () => await _service.CancelAsync(15, 42)
        );
    }

    private class FakeParticipationGrpcClient : IParticipationGrpcClient
    {
        public ParticipationGrpcResponse JoinResponse { get; set; } = null!;
        public ParticipationGrpcResponse CancelResponse { get; set; } = null!;

        public Exception? Failure { get; set; }

        public long LastEventId { get; private set; }
        public long LastUserId { get; private set; }

        public int JoinCalls { get; private set; }
        public int CancelCalls { get; private set; }

        public Task<ParticipationGrpcResponse> JoinEventAsync(
            long eventId,
            long userId)
        {
            LastEventId = eventId;
            LastUserId = userId;
            JoinCalls++;

            if (Failure is not null)
                return Task.FromException<ParticipationGrpcResponse>(Failure);

            return Task.FromResult(JoinResponse);
        }

        public Task<ParticipationGrpcResponse> CancelParticipationAsync(
            long eventId,
            long userId)
        {
            LastEventId = eventId;
            LastUserId = userId;
            CancelCalls++;

            if (Failure is not null)
                return Task.FromException<ParticipationGrpcResponse>(Failure);

            return Task.FromResult(CancelResponse);
        }
    }
}