using System.Globalization;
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
    
    public async Task<EventBrowseResponse> BrowseEventsAsync(
        EventBrowseRequest request)
    {
        var response = await eventClient.BrowseEventsAsync(request);

        var hostIds = response.Events
            .SelectMany(e => e.HostIds)
            .Distinct()
            .ToList();

        var users = await userRepository.GetManyByIdsAsync(hostIds);

        var hostsById = users.ToDictionary(
            u => u.Id,
            u => new HostResponse(u.Id, u.Name));

        var events = new List<EventBrowseItem>();

        foreach (var e in response.Events)
        {
            var hosts = e.HostIds
                .Where(hostsById.ContainsKey)
                .Select(id => hostsById[id])
                .ToList();

            events.Add(new EventBrowseItem(
                e.Id,
                e.Title,
                e.ShortDescription,
                DateTime.Parse(e.DateTime, CultureInfo.InvariantCulture),
                e.Location,
                hosts,
                e.AvailableSpots,
                EventStatusMapper.FromProto(e.Status),
                e.HasPrimaryHostId ? e.PrimaryHostId : null
            ));
        }

        return new EventBrowseResponse(
            events,
            response.Page,
            response.Size,
            response.TotalElements,
            response.TotalPages
        );
    }

    public Task<EventResponse> CancelEventAsync(long eventId, long userId)
    {
        return eventClient.CancelEventAsync(eventId, userId);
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