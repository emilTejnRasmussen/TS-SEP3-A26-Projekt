using System.Text.Json.Serialization;

namespace DTO.Notification;

[JsonConverter(typeof(JsonStringEnumConverter<NotificationType>))]
public enum NotificationType
{
    Unspecified = 0,
    EventCancelled = 1,
    EventUpdated = 2,
    PromotedFromWaitingList = 3
}
