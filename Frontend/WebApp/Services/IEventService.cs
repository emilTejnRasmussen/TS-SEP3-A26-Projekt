using DTO.Event;

namespace WebApp.Services;

public interface IEventService
{
    Task<EventResponse> CreateAsync(CreateEventRequest request);
    Task<EventResponse> UpdateAsync(long eventId, UpdateEventRequest request);
    Task<EventResponse> CancelAsync(long eventId);
    Task<MyEventsResponse> GetMyEventsAsync();
    Task<MyEventsResponse> GetJoinedEventsAsync();
    Task<List<EventOverviewResponse>> GetWaitingListEventsAsync();
    Task<EventBrowseResponse> BrowseAsync(EventBrowseRequest request);
    Task<EventDetailsResponse> GetByIdAsync(long id);
}
