using DTO.Event;

namespace GrpcClient;

public record EventDetailsGrpcResponse(
    long Id,
    string Title,
    string ShortDescription,
    string LongDescription,
    string Location,
    int MaxParticipants,
    DateTime DateTime,
    List<long> HostIds,
    long ParticipantCount,
    List<ParticipantGrpcResponse> SignedUpUsers,
    List<ParticipantGrpcResponse> WaitingListUsers,
    EventStatus Status
);