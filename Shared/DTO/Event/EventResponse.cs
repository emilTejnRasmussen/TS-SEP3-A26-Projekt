namespace DTO.Event;

public record EventResponse(
    long Id,
    string Title,
    string ShortDescription,
    string LongDescription,
    string Location,
    int MaxParticipants,
    DateTime DateTime,
    List<long> HostIds,
    EventStatus Status,
    List<HostResponse>? Hosts = null
);