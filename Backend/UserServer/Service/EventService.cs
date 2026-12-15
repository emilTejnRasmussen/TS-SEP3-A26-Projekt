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

    public async Task<EventDetailsResponse> GetEventByIdAsync(
        long id,
        long? currentUserId)
    {
        var response = await eventClient.GetEventByIdAsync(id);

        var hosts = new List<HostResponse>();

        foreach (var hostId in response.HostIds)
        {
            var user = await userRepository.GetSingleByIdAsync(hostId);
            hosts.Add(new HostResponse(user.Id, user.Name));
        }

        // Default relation to event, when not authenticated
        bool isHost = false;
        bool isSignedUp = false;
        bool isOnWaitingList = false;
        int placeOnWaitingList = 0;

        // If authenticated, finds relation to event to configure frontend
        if (currentUserId.HasValue)
        {
            var userId = currentUserId.Value;

            if (response.HostIds.Contains(userId))
            {
                isHost = true;
            }
            else
            {
                var signedUpUser = response.SignedUpUsers
                    .FirstOrDefault(u => u.UserId == userId);

                if (signedUpUser != null)
                {
                    isSignedUp = true;
                }
                else
                {
                    var waitingListUser = response.WaitingListUsers
                        .FirstOrDefault(u => u.UserId == userId);

                    if (waitingListUser != null)
                    {
                        isOnWaitingList = true;
                        placeOnWaitingList = waitingListUser.PlaceOnWaitingList;
                    }
                }
            }
        }

        // Event capacity
        int participantCount = checked((int)response.ParticipantCount);

        int availableSpots = Math.Max(
            0,
            response.MaxParticipants - participantCount);

        bool isFullyBooked = participantCount >= response.MaxParticipants;

        // Default = participant list is null, only when host it should be added
        // - only SIGNED_UP are added, not those on WAITING_LIST
        List<ParticipantResponse>? participants = null;

        if (isHost)
        {
            participants = new List<ParticipantResponse>();

            foreach (var participant in response.SignedUpUsers)
            {
                var user = await userRepository.GetSingleByIdAsync(
                    participant.UserId);

                participants.Add(new ParticipantResponse(
                    participant.UserId,
                    user.Name,
                    participant.SignupTime,
                    participant.PlaceOnWaitingList
                ));
            }
        }

        return new EventDetailsResponse(
            response.Id,
            response.Title,
            response.ShortDescription,
            response.LongDescription,
            response.Location,
            response.MaxParticipants,
            response.DateTime,
            hosts,
            participantCount,
            availableSpots,
            isHost,
            isSignedUp,
            isOnWaitingList,
            placeOnWaitingList,
            isFullyBooked,
            participants,
            response.Status
        );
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

    public Task<EventResponse> UpdateEventAsync(long eventId, long userId, UpdateEventRequest request)
    {
        return eventClient.UpdateEventAsync(eventId, userId, request);
    }

    public async Task<MyEventsResponse> GetMyEventsAsync(long userId)
    {
        return SplitByDate(await GetManyAsync(hostId: userId));
    }

    public async Task<MyEventsResponse> GetJoinedEventsAsync(long userId)
    {
        return SplitByDate(await eventClient.GetJoinedAsync(userId));
    }

    // Only upcoming events: a waiting list place for an event that is over has no use.
    public async Task<List<EventOverviewResponse>> GetWaitingListEventsAsync(long userId)
    {
        return SplitByDate(await eventClient.GetWaitingListAsync(userId)).UpcomingEvents;
    }

    private static MyEventsResponse SplitByDate(List<EventOverviewResponse> events)
    {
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