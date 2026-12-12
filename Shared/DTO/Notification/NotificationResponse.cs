using DTO.Event;

namespace DTO.Notification;

public record NotificationResponse(
    long Id,
    long EventId,
    string EventTitle,
    EventStatus EventStatus,
    NotificationType Type,
    DateTime CreatedAt,
    bool IsRead
);
