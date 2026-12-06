using DTO.Event;

namespace GrpcClient;

public interface IEventGrpcClient
{
    Task<EventResponse> CreateEventAsync(CreateEventRequest request);
    Task<EventDetailsGrpcResponse> GetEventByIdAsync(long id);
    Task<List<EventOverviewResponse>> GetManyAsync(long? hostId = null);
}