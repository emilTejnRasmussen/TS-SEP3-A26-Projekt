using DTO.Event;
using GrpcClient;
using Repository;
using Service.Interface;

namespace Service;

public class EventService(IEventGrpcClient eventClient, IUserRepository userRepository) : IEventService
{
    public Task<EventResponse> CreateEventAsync(CreateEventRequest request)
    {
        return eventClient.CreateEventAsync(request);
    }

    public async Task<EventResponse> GetEventByIdAsync(long id)
    {
        var response = await eventClient.GetEventByIdAsync(id);

        var hosts = new List<HostResponse>();

        foreach (var hostId in response.HostIds)
        {
            var user = await userRepository.GetSingleByIdAsync(hostId);

            hosts.Add(new HostResponse(user.Id, user.Name));
        }

        return response with { Hosts = hosts };
    }

    public Task<List<EventOverviewResponse>> GetManyAsync(long? hostId = null)
    {
        return eventClient.GetManyAsync(hostId);
    }
    
    public async Task<MyEventsResponse> GetMyEventsAsync(long userId)
    {
        var events = await GetManyAsync(userId);
        var now = DateTime.Now;

        var upcomingEvents = events
            .Where(e => e.DateTime >= now)
            .OrderBy(e => e.DateTime)
            .ToList();

        var pastEvents = events
            .Where(e => e.DateTime < now)
            .OrderByDescending(e => e.DateTime)
            .ToList();

        return new MyEventsResponse(upcomingEvents, pastEvents);
    }
}