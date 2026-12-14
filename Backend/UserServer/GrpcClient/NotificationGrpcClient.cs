using System.Globalization;
using DTO.Notification;
using Proto = Kin.Events;

namespace GrpcClient;

public class NotificationGrpcClient(
    Proto.NotificationService.NotificationServiceClient client)
    : INotificationGrpcClient
{
    public async Task<NotificationListResponse> GetNotificationsAsync(long userId)
    {
        var response = await client.GetNotificationsAsync(
            new Proto.GetNotificationsRequest
            {
                UserId = userId
            });

        return new NotificationListResponse(
            response.Notifications.Select(ToNotificationResponse).ToList(),
            response.UnreadCount
        );
    }

    public async Task<UnreadCountResponse> GetUnreadCountAsync(long userId)
    {
        var response = await client.GetUnreadCountAsync(
            new Proto.GetUnreadCountRequest
            {
                UserId = userId
            });

        return new UnreadCountResponse(response.UnreadCount);
    }

    public async Task<NotificationResponse> MarkAsReadAsync(long notificationId, long userId)
    {
        var response = await client.MarkNotificationAsReadAsync(
            new Proto.MarkNotificationAsReadRequest
            {
                NotificationId = notificationId,
                UserId = userId
            });

        return ToNotificationResponse(response);
    }

    private static NotificationResponse ToNotificationResponse(Proto.NotificationItem item)
    {
        return new NotificationResponse(
            item.Id,
            item.EventId,
            item.EventTitle,
            EventStatusMapper.FromProto(item.EventStatus),
            NotificationTypeMapper.FromProto(item.Type),
            DateTime.Parse(item.CreatedAt, CultureInfo.InvariantCulture),
            item.Read
        );
    }
}
