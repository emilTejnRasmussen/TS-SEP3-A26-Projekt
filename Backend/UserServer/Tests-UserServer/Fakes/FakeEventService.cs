using DTO.Event;
using Service.Interface;

namespace Tests_UserServer.Fakes;

public class FakeEventService : IEventService
{
    public List<EventOverviewResponse> Events { get; set; } = [];

    public long? LastRequestedHostId { get; private set; }

    public int GetManyCalls { get; private set; }

    public Exception? Failure { get; set; }

    public Task<List<EventOverviewResponse>> GetManyAsync(
        long? hostId = null)
    {
        LastRequestedHostId = hostId;
        GetManyCalls++;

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

    public Task<EventResponse> GetEventByIdAsync(long id)
    {
        throw new NotImplementedException();
    }
}