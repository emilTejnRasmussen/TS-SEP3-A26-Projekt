using DTO.Participation;
using GrpcClient;
using Service.Interface;

namespace Service;

public class ParticipationService(
    IParticipationGrpcClient participationClient) : IParticipationService
{
    public async Task<ParticipationResponse> JoinAsync(
        long eventId,
        long userId)
    {
        var response = await participationClient.JoinEventAsync(eventId, userId);

        return new ParticipationResponse(
            response.EventId,
            response.Status,
            response.PlaceOnWaitingList
        );
    }

    public async Task<ParticipationResponse> CancelAsync(
        long eventId,
        long userId)
    {
        var response = await participationClient.CancelParticipationAsync(eventId, userId);

        return new ParticipationResponse(
            response.EventId,
            response.Status,
            response.PlaceOnWaitingList
        );
    }
}