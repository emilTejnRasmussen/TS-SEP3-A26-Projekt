using DTO.Event;
using GrpcClient;

namespace Tests_UserServer.Fakes;

public class FakeEventGrpcClient : IEventGrpcClient
{
    public List<EventOverviewResponse> Events { get; set; } = [];

    public long? LastRequestedHostId { get; private set; }

    public int GetManyCalls { get; private set; }

    public Exception? Failure { get; set; }

    public long? LastCancelledEventId { get; private set; }

    public EventDetailsGrpcResponse EventDetails { get; set; } = null!;

    public long? LastRequestedEventId { get; private set; }

    public int GetEventByIdCalls { get; private set; }

    public long? LastCancellingUserId { get; private set; }

    public int CancelCalls { get; private set; }

    public EventResponse? CancelResponse { get; set; }

    public long? LastUpdatedEventId { get; private set; }

    public long? LastUpdatingUserId { get; private set; }

    public UpdateEventRequest? LastUpdateRequest { get; private set; }

    public int UpdateCalls { get; private set; }

    public EventResponse? UpdateResponse { get; set; }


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

    public List<EventOverviewResponse> JoinedEvents { get; set; } = [];

    public long? LastJoinedUserId { get; private set; }

    public int GetJoinedCalls { get; private set; }

    public Task<List<EventOverviewResponse>> GetJoinedAsync(long userId)
    {
        GetJoinedCalls++;
        LastJoinedUserId = userId;

        if (Failure is not null)
        {
            return Task.FromException<List<EventOverviewResponse>>(Failure);
        }

        return Task.FromResult(JoinedEvents);
    }

    public List<EventOverviewResponse> WaitingListEvents { get; set; } = [];

    public long? LastWaitingListUserId { get; private set; }

    public int GetWaitingListCalls { get; private set; }

    public Task<List<EventOverviewResponse>> GetWaitingListAsync(long userId)
    {
        GetWaitingListCalls++;
        LastWaitingListUserId = userId;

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
}