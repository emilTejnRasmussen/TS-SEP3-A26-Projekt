using DTO.Event;

namespace WebApp.Services;

public interface IEventService
{
    Task<EventResponse> CreateAsync(CreateEventRequest request);
    Task<MyEventsResponse> GetMyEventsAsync();
    Task<EventBrowseResponse> BrowseAsync(EventBrowseRequest request);
}
