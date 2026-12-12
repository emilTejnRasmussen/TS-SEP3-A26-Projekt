using DTO.Notification;

namespace Service.Interface;

public interface INotificationService
{
    Task<NotificationListResponse> GetMyNotificationsAsync(long userId);

    Task<UnreadCountResponse> GetUnreadCountAsync(long userId);

    Task<NotificationResponse> MarkAsReadAsync(long notificationId, long userId);
}
