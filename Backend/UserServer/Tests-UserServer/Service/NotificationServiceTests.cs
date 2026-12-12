using DTO.Event;
using DTO.Notification;
using GrpcClient;
using Proto = Kin.Events;

namespace Tests_UserServer.Service;

[TestFixture]
public class NotificationServiceTests
{
    private FakeNotificationGrpcClient grpcClient = null!;
    private global::Service.NotificationService service = null!;

    [SetUp]
    public void SetUp()
    {
        grpcClient = new FakeNotificationGrpcClient();
        service = new global::Service.NotificationService(grpcClient);
    }

    [Test]
    public async Task GetMyNotificationsAsync_PassesUserIdAndReturnsList()
    {
        var response = await service.GetMyNotificationsAsync(42);

        Assert.Multiple(() =>
        {
            Assert.That(grpcClient.LastUserId, Is.EqualTo(42));
            Assert.That(response, Is.SameAs(grpcClient.ListResponse));
        });
    }

    [Test]
    public async Task GetUnreadCountAsync_PassesUserId()
    {
        grpcClient.CountResponse = new UnreadCountResponse(2);

        var response = await service.GetUnreadCountAsync(42);

        Assert.Multiple(() =>
        {
            Assert.That(grpcClient.LastUserId, Is.EqualTo(42));
            Assert.That(response.UnreadCount, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task MarkAsReadAsync_PassesBothIds()
    {
        await service.MarkAsReadAsync(5, 42);

        Assert.Multiple(() =>
        {
            Assert.That(grpcClient.LastNotificationId, Is.EqualTo(5));
            Assert.That(grpcClient.LastUserId, Is.EqualTo(42));
        });
    }

    [TestCase(0L)]
    [TestCase(-3L)]
    public void Methods_RejectNonPositiveIds(long id)
    {
        Assert.Multiple(() =>
        {
            Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetMyNotificationsAsync(id));
            Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetUnreadCountAsync(id));
            Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.MarkAsReadAsync(id, 42));
            Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.MarkAsReadAsync(5, id));
        });
        Assert.That(grpcClient.Calls, Is.Zero);
    }

    [Test]
    public void GetMyNotificationsAsync_PropagatesGrpcFailure()
    {
        grpcClient.Failure = new InvalidOperationException("gRPC failure");

        Assert.ThrowsAsync<InvalidOperationException>(() => service.GetMyNotificationsAsync(42));
    }

    [TestCase(Proto.NotificationType.EventCancelled, NotificationType.EventCancelled)]
    [TestCase(Proto.NotificationType.EventUpdated, NotificationType.EventUpdated)]
    [TestCase(Proto.NotificationType.PromotedFromWaitingList, NotificationType.PromotedFromWaitingList)]
    [TestCase(Proto.NotificationType.Unspecified, NotificationType.Unspecified)]
    public void NotificationTypeMapper_MapsEveryProtoValue(Proto.NotificationType proto, NotificationType expected)
    {
        Assert.That(NotificationTypeMapper.FromProto(proto), Is.EqualTo(expected));
    }

    private class FakeNotificationGrpcClient : INotificationGrpcClient
    {
        public NotificationListResponse ListResponse { get; } = new([], 0);
        public UnreadCountResponse CountResponse { get; set; } = new(0);
        public Exception? Failure { get; set; }
        public long LastUserId { get; private set; }
        public long LastNotificationId { get; private set; }
        public int Calls { get; private set; }

        public Task<NotificationListResponse> GetNotificationsAsync(long userId)
        {
            Calls++;
            LastUserId = userId;
            return Failure is not null
                ? Task.FromException<NotificationListResponse>(Failure)
                : Task.FromResult(ListResponse);
        }

        public Task<UnreadCountResponse> GetUnreadCountAsync(long userId)
        {
            Calls++;
            LastUserId = userId;
            return Task.FromResult(CountResponse);
        }

        public Task<NotificationResponse> MarkAsReadAsync(long notificationId, long userId)
        {
            Calls++;
            LastNotificationId = notificationId;
            LastUserId = userId;
            return Task.FromResult(new NotificationResponse(
                notificationId, 7, "Brætspilsaften", EventStatus.Active,
                NotificationType.EventCancelled, DateTime.Now, true));
        }
    }
}
