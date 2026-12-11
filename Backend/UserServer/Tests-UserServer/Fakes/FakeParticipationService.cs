using DTO.Participation;
using Service.Interface;

namespace Tests_UserServer.Fakes;

public class FakeParticipationService : IParticipationService
{
    public long? LastRequestedEventId { get; private set; }

    public long? LastRequestedUserId { get; private set; }

    public int JoinCalls { get; private set; }

    public int CancelCalls { get; private set; }

    public Exception? Failure { get; set; }

    public ParticipationResponse Response { get; set; } =
        new(1, "SIGNED_UP", 0);

    public Task<ParticipationResponse> JoinAsync(
        long eventId,
        long userId)
    {
        LastRequestedEventId = eventId;
        LastRequestedUserId = userId;
        JoinCalls++;

        if (Failure is not null)
        {
            return Task.FromException<ParticipationResponse>(Failure);
        }

        return Task.FromResult(Response);
    }

    public Task<ParticipationResponse> CancelAsync(
        long eventId,
        long userId)
    {
        LastRequestedEventId = eventId;
        LastRequestedUserId = userId;
        CancelCalls++;

        if (Failure is not null)
        {
            return Task.FromException<ParticipationResponse>(Failure);
        }

        return Task.FromResult(Response);
    }
}