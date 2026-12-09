using DTO.Event;

namespace GrpcClient;

public interface IEventGrpcClient
{
    Task<EventResponse> CreateEventAsync(CreateEventRequest request);
    Task<EventResponse> GetEventByIdAsync(long id);
    Task<List<EventOverviewResponse>> GetManyAsync(long? hostId = null);
    Task<Kin.Events.BrowseEventsResponse> BrowseEventsAsync(EventBrowseRequest request);
    Task<EventResponse> CancelEventAsync(long eventId, long userId);
}