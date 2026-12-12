using DTO.Notification;

namespace WebApp.Services;

public interface INotificationService
{
    Task<NotificationListResponse> GetMyNotificationsAsync();
    Task<UnreadCountResponse> GetUnreadCountAsync();
    Task<NotificationResponse> MarkAsReadAsync(long notificationId);
}
