using DTO.Notification;

namespace GrpcClient;

public interface INotificationGrpcClient
{
    Task<NotificationListResponse> GetNotificationsAsync(long userId);

    Task<UnreadCountResponse> GetUnreadCountAsync(long userId);

    Task<NotificationResponse> MarkAsReadAsync(long notificationId, long userId);
}
