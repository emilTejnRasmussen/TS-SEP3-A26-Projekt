using DTO.Notification;
using GrpcClient;
using Service.Interface;

namespace Service;

public class NotificationService(
    INotificationGrpcClient notificationClient) : INotificationService
{
    public Task<NotificationListResponse> GetMyNotificationsAsync(long userId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);

        return notificationClient.GetNotificationsAsync(userId);
    }

    public Task<UnreadCountResponse> GetUnreadCountAsync(long userId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);

        return notificationClient.GetUnreadCountAsync(userId);
    }

    public Task<NotificationResponse> MarkAsReadAsync(long notificationId, long userId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(notificationId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);

        return notificationClient.MarkAsReadAsync(notificationId, userId);
    }
}
