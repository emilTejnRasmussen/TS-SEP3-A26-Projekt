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

        return new EventResponse(
            response.Id,
            response.Title,
            response.ShortDescription,
            response.LongDescription,
            response.Location,
            response.MaxParticipants,
            DateTime.Parse(response.DateTime, CultureInfo.InvariantCulture),
            [.. response.HostIds]
        );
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
            response.WaitingListUsers.Select(MapParticipant).ToList()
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
        var request = new Kin.Events.GetManyEventsRequest();

        if (hostId.HasValue)
        {
            request.HostId = hostId.Value;
        }

        var response = await client.GetManyEventsAsync(request);

        return response.Events
            .Select(e => new EventOverviewResponse(
                e.Id,
                e.Title,
                e.ShortDescription,
                e.Location,
                DateTime.Parse(e.DateTime, CultureInfo.InvariantCulture)
            ))
            .ToList();
    }
}