namespace DTO.Event;

public record MyEventsResponse(
    List<EventOverviewResponse> UpcomingEvents,
    List<EventOverviewResponse> PastEvents
);