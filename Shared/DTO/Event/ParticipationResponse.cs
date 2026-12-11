namespace DTO.Participation;

public record ParticipationResponse(
    long EventId,
    string Status,
    int PlaceOnWaitingList
);