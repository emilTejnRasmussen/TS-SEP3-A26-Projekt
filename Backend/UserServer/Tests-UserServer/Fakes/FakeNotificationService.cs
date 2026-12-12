using DTO.Event;
using DTO.Notification;
using Service.Interface;

namespace Tests_UserServer.Fakes;

public class FakeNotificationService : INotificationService
{
    public long? LastUserId { get; private set; }

    public long? LastNotificationId { get; private set; }

    public Exception? Failure { get; set; }

    public NotificationListResponse ListResponse { get; set; } = new([], 0);

    public UnreadCountResponse CountResponse { get; set; } = new(0);

    public NotificationResponse ItemResponse { get; set; } = new(
        1, 7, "Brætspilsaften", EventStatus.Active,
        NotificationType.EventCancelled, new DateTime(2026, 12, 12, 14, 30, 0), true);

    public Task<NotificationListResponse> GetMyNotificationsAsync(long userId)
    {
        LastUserId = userId;

        return Failure is not null
            ? Task.FromException<NotificationListResponse>(Failure)
            : Task.FromResult(ListResponse);
    }

    public Task<UnreadCountResponse> GetUnreadCountAsync(long userId)
    {
        LastUserId = userId;

        return Failure is not null
            ? Task.FromException<UnreadCountResponse>(Failure)
            : Task.FromResult(CountResponse);
    }

    public Task<NotificationResponse> MarkAsReadAsync(long notificationId, long userId)
    {
        LastNotificationId = notificationId;
        LastUserId = userId;

        return Failure is not null
            ? Task.FromException<NotificationResponse>(Failure)
            : Task.FromResult(ItemResponse);
    }
}
