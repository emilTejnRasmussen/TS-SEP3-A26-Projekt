using DTO.Event;
using GrpcClient;

namespace Tests_UserServer.Fakes;

public class FakeEventGrpcClient : IEventGrpcClient
{
    public List<EventOverviewResponse> Events { get; set; } = [];

    public long? LastRequestedHostId { get; private set; }

    public int GetManyCalls { get; private set; }

    public Exception? Failure { get; set; }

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

    public Task<EventResponse> GetEventByIdAsync(long id)
    {
        throw new NotImplementedException();
    }
    
    public EventBrowseRequest? LastBrowseRequest
    {
        get;
        private set;
    }

    public int BrowseCalls { get; private set; }

    public Kin.Events.BrowseEventsResponse BrowseResponse
    {
        get;
        set;
    } = new();

    public Task<Kin.Events.BrowseEventsResponse> BrowseEventsAsync(
        EventBrowseRequest request)
    {
        LastBrowseRequest = request;
        BrowseCalls++;

        if (Failure is not null)
        {
            return Task.FromException<Kin.Events.BrowseEventsResponse>(
                Failure);
        }

        return Task.FromResult(BrowseResponse);
    }
}