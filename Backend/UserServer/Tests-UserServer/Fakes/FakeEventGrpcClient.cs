using DTO.Event;
using GrpcClient;

namespace Tests_UserServer.Fakes;

public class FakeEventGrpcClient : IEventGrpcClient
{
    public List<EventOverviewResponse> Events { get; set; } = [];

    public long? LastRequestedHostId { get; private set; }

    public int GetManyCalls { get; private set; }

    public Exception? Failure { get; set; }

    public EventDetailsGrpcResponse EventDetails { get; set; } = null!;

    public long? LastRequestedEventId { get; private set; }

    public int GetEventByIdCalls { get; private set; }

    public Task<List<EventOverviewResponse>> GetManyAsync(
        long? hostId = null)
    {
        GetManyCalls++;
        LastRequestedHostId = hostId;

        if (Failure is not null)
        {
            return Task.FromException<List<EventOverviewResponse>>(
                Failure);
        }

        return Task.FromResult(Events);
    }

    public Task<EventResponse> CreateEventAsync(
        CreateEventRequest request)
    {
        throw new NotImplementedException();
    }

    public Task<EventDetailsGrpcResponse> GetEventByIdAsync(long id)
    {
        GetEventByIdCalls++;
        LastRequestedEventId = id;

        if (Failure is not null)
        {
            return Task.FromException<EventDetailsGrpcResponse>(Failure);
        }

        return Task.FromResult(EventDetails);
    }
}