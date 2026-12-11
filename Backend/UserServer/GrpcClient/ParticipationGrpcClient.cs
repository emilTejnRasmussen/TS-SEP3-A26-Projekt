using Proto = Kin.Events;

namespace GrpcClient;

public class ParticipationGrpcClient(
    Proto.ParticipationService.ParticipationServiceClient client)
    : IParticipationGrpcClient
{
    public async Task<ParticipationGrpcResponse> JoinEventAsync(
        long eventId,
        long userId)
    {
        var response = await client.JoinEventAsync(
            new Proto.JoinEventRequest
            {
                EventId = eventId,
                UserId = userId
            });

        return new ParticipationGrpcResponse(
            response.EventId,
            response.UserId,
            response.Status.ToString(),
            response.PlaceOnWaitingList
        );
    }

    public async Task<ParticipationGrpcResponse> CancelParticipationAsync(
        long eventId,
        long userId)
    {
        var response = await client.CancelParticipationAsync(
            new Proto.CancelParticipationRequest
            {
                EventId = eventId,
                UserId = userId
            });

        return new ParticipationGrpcResponse(
            response.EventId,
            response.UserId,
            response.Status.ToString(),
            response.PlaceOnWaitingList
        );
    }
}