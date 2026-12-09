using DTO.Event;

namespace Service.Interface;

public interface IEventService
{
    Task<EventResponse> CreateEventAsync(CreateEventRequest request);
    Task<EventResponse> GetEventByIdAsync(long id);
    Task<List<EventOverviewResponse>> GetManyAsync(long? hostId = null);
    Task<MyEventsResponse> GetMyEventsAsync(long userId);
    Task<EventBrowseResponse> BrowseEventsAsync(EventBrowseRequest request);
    Task<EventResponse> CancelEventAsync(long eventId, long userId);
}