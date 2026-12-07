using DTO.Event;

namespace WebApp.Services;

public interface IEventService
{
    Task<EventResponse> CreateAsync(CreateEventRequest request);
    Task<List<EventOverviewResponse>> GetAllAsync();
    Task<MyEventsResponse> GetMyEventsAsync();
    Task<EventDetailsResponse> GetByIdAsync(long id);
}
