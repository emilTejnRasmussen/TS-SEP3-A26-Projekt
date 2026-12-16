using System.Globalization;
using DTO.Event;
using Proto = Kin.Events;

namespace GrpcClient;

public class EventGrpcClient(Proto.EventService.EventServiceClient client) : IEventGrpcClient
{
    public async Task<EventResponse> CreateEventAsync(CreateEventRequest request)
    {
        var grpcRequest = new Proto.CreateEventRequest
        {
            Title = request.Title,
            ShortDescription = request.ShortDescription,
            LongDescription = request.LongDescription,
            Location = request.Location,
            MaxParticipants = request.MaxParticipants,
            DateTime = request.DateTime.ToString("yyyy-MM-dd'T'HH:mm:ss")
        };

        grpcRequest.HostIds.AddRange(request.HostIds);

        var response = await client.CreateEventAsync(grpcRequest);

        return ToEventResponse(response);
    }

    public async Task<EventDetailsGrpcResponse> GetEventByIdAsync(long id)
    {
        var response = await client.GetEventDetailsAsync(
            new Proto.GetEventDetailsRequest
            {
                EventId = id
            });

        return new EventDetailsGrpcResponse(
            response.EventId,
            response.Title,
            response.ShortDescription,
            response.LongDescription,
            response.Location,
            response.MaxParticipants,
            DateTime.Parse(response.DateTime, CultureInfo.InvariantCulture),
            response.HostIds.ToList(),
            response.ParticipantCount,
            response.SignedUpUsers.Select(MapParticipant).ToList(),
            response.WaitingListUsers.Select(MapParticipant).ToList(),
            EventStatusMapper.FromProto(response.Status)
        );
    }

    private static ParticipantGrpcResponse MapParticipant(
        Proto.ParticipantDetails participant)
    {
        return new ParticipantGrpcResponse(
            participant.UserId,
            DateTime.Parse(participant.SignupTime, CultureInfo.InvariantCulture),
            participant.PlaceOnWaitingList
        );
    }

    public async Task<List<EventOverviewResponse>> GetManyAsync(long? hostId = null)
    {
        var request = new Proto.GetManyEventsRequest();

        if (hostId.HasValue)
        {
            request.HostId = hostId.Value;
        }

        var response = await client.GetManyEventsAsync(request);

        return response.Events.Select(ToEventOverviewResponse).ToList();
    }

    public async Task<List<EventOverviewResponse>> GetJoinedAsync(long userId)
    {
        var response = await client.GetJoinedEventsAsync(
            new Proto.GetJoinedEventsRequest
            {
                UserId = userId
            });

        return response.Events.Select(ToEventOverviewResponse).ToList();
    }

    public async Task<List<EventOverviewResponse>> GetWaitingListAsync(long userId)
    {
        var response = await client.GetWaitingListEventsAsync(
            new Proto.GetWaitingListEventsRequest
            {
                UserId = userId
            });

        return response.Events.Select(ToEventOverviewResponse).ToList();
    }

    private static EventOverviewResponse ToEventOverviewResponse(Proto.EventOverviewResponse e)
    {
        return new EventOverviewResponse(
            e.Id,
            e.Title,
            e.ShortDescription,
            e.Location,
            DateTime.Parse(e.DateTime, CultureInfo.InvariantCulture),
            EventStatusMapper.FromProto(e.Status)
        );
    }

    public async Task<Proto.BrowseEventsResponse> BrowseEventsAsync(
        EventBrowseRequest request)
    {
        var grpcRequest = new Proto.BrowseEventsRequest
        {
            Page = request.Page,
            Size = request.Size
        };

        if (request.MaxParticipants.HasValue)
        {
            grpcRequest.MaxParticipants = request.MaxParticipants.Value;
        }

        if (request.StartsAfter.HasValue)
        {
            grpcRequest.StartsAfter = request.StartsAfter.Value
                .ToString("yyyy-MM-dd'T'HH:mm:ss");
        }

        if (request.StartsBefore.HasValue)
        {
            grpcRequest.StartsBefore = request.StartsBefore.Value
                .ToString("yyyy-MM-dd'T'HH:mm:ss");
        }

        return await client.BrowseEventsAsync(grpcRequest);
    }

    public async Task<EventResponse> CancelEventAsync(long eventId, long userId)
    {
        var request = new Proto.CancelEventRequest
        {
            EventId = eventId,
            UserId = userId
        };

        var response = await client.CancelEventAsync(request);

        return ToEventResponse(response);
    }

    public async Task<EventResponse> UpdateEventAsync(long eventId, long userId, UpdateEventRequest request)
    {
        var grpcRequest = new Proto.UpdateEventRequest
        {
            EventId = eventId,
            UserId = userId,
            Title = request.Title,
            ShortDescription = request.ShortDescription,
            LongDescription = request.LongDescription ?? "",
            Location = request.Location,
            MaxParticipants = request.MaxParticipants,
            DateTime = request.DateTime.ToString(
                "yyyy-MM-dd'T'HH:mm:ss",
                CultureInfo.InvariantCulture)
        };

        var response = await client.UpdateEventAsync(grpcRequest);

        return ToEventResponse(response);
    }

    private static EventResponse ToEventResponse(Proto.EventResponse response)
    {
        return new EventResponse(
            response.Id,
            response.Title,
            response.ShortDescription,
            response.LongDescription,
            response.Location,
            response.MaxParticipants,
            DateTime.Parse(response.DateTime, CultureInfo.InvariantCulture),
            [.. response.HostIds],
            EventStatusMapper.FromProto(response.Status)
        );
    }
}