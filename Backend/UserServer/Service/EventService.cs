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
            participants
        );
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