using DTO.Participation;

namespace Service.Interface;

public interface IParticipationService
{
    Task<ParticipationResponse> JoinAsync(long eventId, long userId);
    Task<ParticipationResponse> CancelAsync(long eventId, long userId);
}