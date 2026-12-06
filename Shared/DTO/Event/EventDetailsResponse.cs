namespace DTO.Event;

public record EventDetailsResponse(
    long Id,
    string Title,
    string ShortDescription,
    string LongDescription,
    string Location,
    int MaxParticipants,
    DateTime DateTime,
    List<HostResponse> Hosts,
    int ParticipantCount,
    int AvailableSpots,
    bool IsHost,
    bool IsParticipating,
    bool IsFullyBooked,
    List<ParticipantResponse>? Participants
);