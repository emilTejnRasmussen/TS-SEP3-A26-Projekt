using DTO.Notification;
using Proto = Kin.Events;

namespace GrpcClient;

public static class NotificationTypeMapper
{
    public static NotificationType FromProto(Proto.NotificationType type)
    {
        return type switch
        {
            Proto.NotificationType.EventCancelled => NotificationType.EventCancelled,
            Proto.NotificationType.EventUpdated => NotificationType.EventUpdated,
            Proto.NotificationType.PromotedFromWaitingList => NotificationType.PromotedFromWaitingList,
            _ => NotificationType.Unspecified
        };
    }
}
