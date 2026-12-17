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
    
    public long? LastCancelledEventId { get; private set; }

    public long? LastCancellingUserId { get; private set; }

    public int CancelCalls { get; private set; }

    public EventResponse? CancelResponse { get; set; }

    public long? LastUpdatedEventId { get; private set; }

    public long? LastUpdatingUserId { get; private set; }

    public UpdateEventRequest? LastUpdateRequest { get; private set; }

    public int UpdateCalls { get; private set; }

    public EventResponse? UpdateResponse { get; set; }

    public Task<EventResponse> UpdateEventAsync(
        long eventId,
        long userId,
        UpdateEventRequest request)
    {
        LastUpdatedEventId = eventId;
        LastUpdatingUserId = userId;
        LastUpdateRequest = request;
        UpdateCalls++;

        if (Failure is not null)
        {
            return Task.FromException<EventResponse>(Failure);
        }

        return Task.FromResult(
            UpdateResponse ?? throw new InvalidOperationException(
                "UpdateResponse has not been configured.")
        );
    }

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

    public MyEventsResponse JoinedEvents { get; set; } = new([], []);

    public long? LastJoinedUserId { get; private set; }

    public int GetJoinedEventsCalls { get; private set; }

    public Task<MyEventsResponse> GetJoinedEventsAsync(long userId)
    {
        LastJoinedUserId = userId;
        GetJoinedEventsCalls++;

        if (Failure is not null)
        {
            return Task.FromException<MyEventsResponse>(Failure);
        }

        return Task.FromResult(JoinedEvents);
    }

    public List<EventOverviewResponse> WaitingListEvents { get; set; } = [];

    public long? LastWaitingListUserId { get; private set; }

    public int GetWaitingListEventsCalls { get; private set; }

    public Task<List<EventOverviewResponse>> GetWaitingListEventsAsync(long userId)
    {
        LastWaitingListUserId = userId;
        GetWaitingListEventsCalls++;

        if (Failure is not null)
        {
            return Task.FromException<List<EventOverviewResponse>>(Failure);
        }

        return Task.FromResult(WaitingListEvents);
    }

    public CreateEventRequest? LastCreateRequest { get; private set; }

    public int CreateCalls { get; private set; }

    public EventResponse? CreateResponse { get; set; }

    public Task<EventResponse> CreateEventAsync(
        CreateEventRequest request)
    {
        LastCreateRequest = request;
        CreateCalls++;

        if (Failure is not null)
        {
            return Task.FromException<EventResponse>(Failure);
        }

        return Task.FromResult(
            CreateResponse ?? throw new InvalidOperationException(
                "CreateResponse has not been configured.")
        );
    }

    public Task<EventDetailsResponse> GetEventByIdAsync(long id, long? currentUserId)
    {
        throw new NotImplementedException();
    }
    
    public EventBrowseRequest? LastBrowseRequest
    {
        get;
        private set;
    }

    public int BrowseCalls { get; private set; }

    public EventBrowseResponse BrowseResponse
    {
        get;
        set;
    } = new([], 0, 20, 0, 0);

    public Task<EventBrowseResponse> BrowseEventsAsync(
        EventBrowseRequest request)
    {
        LastBrowseRequest = request;
        BrowseCalls++;

        if (Failure is not null)
        {
            return Task.FromException<EventBrowseResponse>(Failure);
        }

        return Task.FromResult(BrowseResponse);
    }

    public Task<EventResponse> CancelEventAsync(long eventId, long userId)
    {
        LastCancelledEventId = eventId;
        LastCancellingUserId = userId;
        CancelCalls++;

        if (Failure is not null)
        {
            return Task.FromException<EventResponse>(Failure);
        }

        return Task.FromResult(
            CancelResponse ?? throw new InvalidOperationException(
                "CancelResponse has not been configured.")
        );
    }
}