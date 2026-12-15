using DTO.Event;

namespace Service.Interface;

public interface IEventService
{
    Task<EventResponse> CreateEventAsync(CreateEventRequest request);
    Task<EventDetailsResponse> GetEventByIdAsync(long id, long? currentUserId);
    Task<List<EventOverviewResponse>> GetManyAsync(long? hostId = null);
    Task<MyEventsResponse> GetMyEventsAsync(long userId);
    Task<MyEventsResponse> GetJoinedEventsAsync(long userId);
    Task<List<EventOverviewResponse>> GetWaitingListEventsAsync(long userId);
    Task<EventBrowseResponse> BrowseEventsAsync(EventBrowseRequest request);
    Task<EventResponse> CancelEventAsync(long eventId, long userId);
    Task<EventResponse> UpdateEventAsync(long eventId, long userId, UpdateEventRequest request);
}