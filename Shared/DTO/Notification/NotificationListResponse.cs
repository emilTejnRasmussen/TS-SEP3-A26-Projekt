namespace DTO.Notification;

public record NotificationListResponse(
    List<NotificationResponse> Notifications,
    int UnreadCount
);
