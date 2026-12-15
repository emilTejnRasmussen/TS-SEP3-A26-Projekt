using DTO.Event;

namespace GrpcClient;

public interface IEventGrpcClient
{
    Task<EventResponse> CreateEventAsync(CreateEventRequest request);
    Task<EventDetailsGrpcResponse> GetEventByIdAsync(long id);
    Task<List<EventOverviewResponse>> GetManyAsync(long? hostId = null);
    Task<List<EventOverviewResponse>> GetJoinedAsync(long userId);
    Task<List<EventOverviewResponse>> GetWaitingListAsync(long userId);
    Task<Kin.Events.BrowseEventsResponse> BrowseEventsAsync(EventBrowseRequest request);
    Task<EventResponse> CancelEventAsync(long eventId, long userId);
    Task<EventResponse> UpdateEventAsync(long eventId, long userId, UpdateEventRequest request);
}