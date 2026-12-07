using DTO.Event;
using Service.Interface;

namespace Tests_UserServer.Fakes;

public class FakeEventService : IEventService
{
    public List<EventOverviewResponse> Events { get; set; } = [];

    public MyEventsResponse MyEvents { get; set; } = new([], []);

    public long? LastRequestedHostId { get; private set; }

    public long? LastRequestedUserId { get; private set; }

    public int GetManyCalls { get; private set; }

    public int GetMyEventsCalls { get; private set; }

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

    public Task<MyEventsResponse> GetMyEventsAsync(long userId)
    {
        LastRequestedUserId = userId;
        GetMyEventsCalls++;

        if (Failure is not null)
        {
            return Task.FromException<MyEventsResponse>(Failure);
        }

        return Task.FromResult(MyEvents);
    }

    public Task<EventBrowseResponse> BrowseEventsAsync(EventBrowseRequest request)
    {
        throw new NotImplementedException();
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