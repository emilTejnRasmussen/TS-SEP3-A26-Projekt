namespace GrpcClient;

public record ParticipationGrpcResponse(
    long EventId,
    long UserId,
    string Status,
    int PlaceOnWaitingList
);