using DTO.Event;
using Proto = Kin.Events;

namespace GrpcClient;

public static class EventStatusMapper
{
    public static EventStatus FromProto(Proto.EventStatus status)
    {
        return status switch
        {
            Proto.EventStatus.Active => EventStatus.Active,
            Proto.EventStatus.Cancelled => EventStatus.Cancelled,
            _ => EventStatus.Unspecified
        };
    }
}