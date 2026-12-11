namespace GrpcClient;

public interface IParticipationGrpcClient
{
    Task<ParticipationGrpcResponse> JoinEventAsync(long eventId, long userId);

    Task<ParticipationGrpcResponse> CancelParticipationAsync(long eventId, long userId);
}