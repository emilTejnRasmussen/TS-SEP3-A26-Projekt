using DTO.Participation;

namespace WebApp.Services;

public interface IParticipationService
{
    Task<ParticipationResponse> JoinAsync(long eventId);
    Task<ParticipationResponse> CancelAsync(long eventId);
}