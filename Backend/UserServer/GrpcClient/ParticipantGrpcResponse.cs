namespace GrpcClient;

public record ParticipantGrpcResponse(
    long UserId,
    DateTime SignupTime,
    int PlaceOnWaitingList
);